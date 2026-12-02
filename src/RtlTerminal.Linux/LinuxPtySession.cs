using System.Diagnostics;
using System.Text;
namespace RtlTerminal.Linux;

public sealed class LinuxPtySession : IAsyncDisposable
{
    private readonly Process process;
    private readonly SemaphoreSlim gate = new(1,1);
    private readonly Stream input;
    private readonly StreamReader output;
    private bool closed;
    public LinuxPtySession(string helper, string shell, IEnumerable<string> arguments, int columns=80, int rows=24)
    {
        if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException();
        Validate(columns,rows);
        var info = new ProcessStartInfo(Path.GetFullPath(helper)) { UseShellExecute=false, RedirectStandardInput=true, RedirectStandardOutput=true };
        info.ArgumentList.Add(columns.ToString(System.Globalization.CultureInfo.InvariantCulture));
        info.ArgumentList.Add(rows.ToString(System.Globalization.CultureInfo.InvariantCulture));
        info.ArgumentList.Add(shell);
        foreach(var arg in arguments) info.ArgumentList.Add(arg);
        process=Process.Start(info) ?? throw new InvalidOperationException("PTY helper failed to start.");
        input=process.StandardInput.BaseStream;
        output=new StreamReader(process.StandardOutput.BaseStream,new UTF8Encoding(false),false);
    }
    private static void Validate(int columns,int rows)
    { if(columns is <1 or >65535 || rows is <1 or >65535) throw new ArgumentOutOfRangeException(); }
    public ValueTask<int> ReadAsync(Memory<char> buffer,CancellationToken ct=default)=>output.ReadAsync(buffer,ct);
    public async Task SendAsync(string text,CancellationToken ct=default)
    {
        var data=Encoding.UTF8.GetBytes(text);
        await gate.WaitAsync(ct);
        try {
            ObjectDisposedException.ThrowIf(closed,this);
            for(int offset=0;offset<data.Length;){
                int n=Math.Min(65535,data.Length-offset);
                byte[] frame=new byte[n+3];frame[0]=(byte)'I';frame[1]=(byte)(n>>8);frame[2]=(byte)n;
                Buffer.BlockCopy(data,offset,frame,3,n);
                await input.WriteAsync(frame);offset+=n;
            }
            await input.FlushAsync();
        } finally { gate.Release(); }
    }
    public async Task ResizeAsync(int columns,int rows,CancellationToken ct=default)
    {
        Validate(columns,rows);
        await gate.WaitAsync(ct);
        try {
            ObjectDisposedException.ThrowIf(closed,this);
            await input.WriteAsync(new byte[]{(byte)'R',(byte)(columns>>8),(byte)columns,(byte)(rows>>8),(byte)rows});
            await input.FlushAsync();
        } finally { gate.Release(); }
    }
    public async Task<int> WaitForExitAsync(CancellationToken ct=default)
    { await process.WaitForExitAsync(ct);return process.ExitCode; }
    public async ValueTask DisposeAsync()
    {
        await gate.WaitAsync();
        try {
            if(closed)return;
            closed=true;
            try { await input.WriteAsync(new byte[]{(byte)'Q'});await input.FlushAsync(); } catch(IOException) {}
            input.Close();
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(2));
            try {await process.WaitForExitAsync(timeout.Token);}catch(OperationCanceledException){if(!process.HasExited)process.Kill(entireProcessTree:true);await process.WaitForExitAsync();}
            output.Dispose();process.Dispose();
        } finally {gate.Release();}
    }
}
