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

var model=new RtlTerminal.TerminalBuffer(80,24);
var snapshot=model.Process("\x1b[31mسلام\x1b[0m ABC 123");
var segments=RtlTerminal.RenderLayout.Build(snapshot.Lines[0],false,80);
if(!segments.Any(s=>s.RightToLeft&&s.Style.Foreground!=null))throw new Exception("RTL color lost");
if(RtlTerminal.RenderLayout.CellWidth("界")!=2||RtlTerminal.RenderLayout.CellWidth("س\u0650")!=1)throw new Exception("Cell width");
var positions=segments.SelectMany(s=>Enumerable.Range(s.LogicalColumn,s.Width)).Select(x=>RtlTerminal.RenderLayout.CursorColumn(segments,x)).ToArray();
if(positions.Distinct().Count()!=positions.Length)throw new Exception("Cursor mapping overlaps");
snapshot=model.Process("\x1b[?1049h\x1b[?1006h\x1b[?1000h\x1b[?2004h");
if(!snapshot.Modes.AlternateScreen||!snapshot.Modes.SgrMouse||snapshot.Modes.MouseTrackingMode==0||!snapshot.Modes.BracketedPaste)throw new Exception("TUI modes");
Console.WriteLine("RTL layout and TUI mode checks passed.");
