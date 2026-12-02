using RtlTerminal.Linux;
using System.Text;
using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
await using var session = new LinuxPtySession(args[0], "/bin/bash", new[]{"--noprofile","--norc","-c","stty -echo; printf 'READY\\n'; read -r line; printf 'RESULT:%s\\n' \"$line\"; stty size"});
var buffer = new char[1024];
var output = new StringBuilder();
while (!output.ToString().Contains("READY")) {
    int n = await session.ReadAsync(buffer,timeout.Token);
    if(n==0) throw new Exception("PTY closed early");
    output.Append(buffer,0,n);
}
await session.ResizeAsync(100,30,timeout.Token);
await session.SendAsync("سلام دنیا\n",timeout.Token);
while(true) {
    int n=await session.ReadAsync(buffer,timeout.Token);
    if(n==0)break;
    output.Append(buffer,0,n);
}
if(await session.WaitForExitAsync(timeout.Token)!=0 || !output.ToString().Contains("RESULT:سلام دنیا") || !output.ToString().Contains("30 100")) throw new Exception(output.ToString());
Console.WriteLine("PTY UTF-8 input/output and resize passed.");
