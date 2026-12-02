using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using RtlTerminal.Linux;
namespace RtlTerminal.Desktop;

// Initial line-oriented preview. A cell-based renderer and direct TUI input follow.
public sealed class TerminalWindow : Window
{
    private readonly TerminalBuffer buffer = new(100,30);
    private readonly StackPanel lines = new() { Spacing = 2 };
    private readonly ScrollViewer scroll;
    private readonly TextBox command = new() { Watermark = "Type a command / دستور را وارد کنید" };
    private readonly TextBlock status = new() { Text = "Starting Bash…" };
    private readonly CancellationTokenSource lifetime = new();
    private LinuxPtySession? session;
    private Task? reader;
    private bool closing;
    public TerminalWindow()
    {
        Title="RtlTerminal Linux — Alpha preview";
        Width=1000; Height=680; MinWidth=500; MinHeight=350;
        var root=new Grid { RowDefinitions=new RowDefinitions("Auto,*,Auto,Auto"), Margin=new Thickness(16) };
        var header=new TextBlock { Text="RTL TERMINAL  /  LINUX", FontSize=20, FontWeight=FontWeight.Bold, Margin=new Thickness(0,0,0,12) };
        root.Children.Add(header);
        scroll=new ScrollViewer { Content=lines, HorizontalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, VerticalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        var panel=new Border { Background=Brush.Parse("#111827"), Padding=new Thickness(12), CornerRadius=new CornerRadius(8), Child=scroll };
        Grid.SetRow(panel,1); root.Children.Add(panel);
        var input=new Grid { ColumnDefinitions=new ColumnDefinitions("*,Auto,Auto"), Margin=new Thickness(0,12,0,8) };
        input.Children.Add(command);
        var send=new Button { Content="Send", Margin=new Thickness(8,0,0,0) };
        send.Click+=async (_,_)=>await SendCommand();
        Grid.SetColumn(send,1); input.Children.Add(send);
        var interrupt=new Button { Content="Ctrl+C", Margin=new Thickness(8,0,0,0) };
        interrupt.Click+=async (_,_)=>await SendText("\u0003");
        Grid.SetColumn(interrupt,2); input.Children.Add(interrupt);
        Grid.SetRow(input,2);root.Children.Add(input);
        Grid.SetRow(status,3);root.Children.Add(status);
        Content=root;
        command.KeyDown+=async (_,e)=>{if(e.Key==Key.Enter){e.Handled=true;await SendCommand();}};
        Opened+=(_,_)=>Start();
        Closing+=OnClosing;
    }
    private void Start()
    {
        try {
            var shell=Environment.GetEnvironmentVariable("SHELL");
            if(string.IsNullOrWhiteSpace(shell)||!File.Exists(shell))shell="/bin/bash";
            session=new LinuxPtySession(Path.Combine(AppContext.BaseDirectory,"rtl-pty"),shell,new[]{"-i"},100,30);
            status.Text="Connected · "+shell+" · 100 × 30 · preview";
            reader=ReadLoop(session);
            command.Focus();
        } catch(Exception ex){status.Text=ex.Message;command.IsEnabled=false;}
    }
    private async Task SendCommand()
    {
        var value=command.Text??"";
        command.Text="";
        await SendText(value+"\n");
    }
    private async Task SendText(string value)
    {
        if(session is null||closing)return;
        try {await session.SendAsync(value,lifetime.Token);}
        catch(Exception ex){if(!closing)status.Text=ex.Message;}
    }
    private async Task ReadLoop(LinuxPtySession current)
    {
        try {
            var chunk=new char[4096];
            while(!lifetime.IsCancellationRequested){
                int n=await current.ReadAsync(chunk,lifetime.Token).ConfigureAwait(false);
                if(n==0)break;
                var snapshot=buffer.Process(new string(chunk,0,n));
                foreach(var response in snapshot.Responses)await current.SendAsync(response,lifetime.Token).ConfigureAwait(false);
                await Dispatcher.UIThread.InvokeAsync(()=>Render(snapshot));
            }
            if(!closing){int exit=await current.WaitForExitAsync(lifetime.Token);await Dispatcher.UIThread.InvokeAsync(()=>{status.Text="Shell exited: "+exit;command.IsEnabled=false;});}
        }catch(OperationCanceledException){}catch(Exception ex){if(!closing)await Dispatcher.UIThread.InvokeAsync(()=>status.Text=ex.Message);}
    }
    private void Render(TerminalSnapshot snapshot)
    {
        if(closing)return;
        lines.Children.Clear();
        foreach(var line in snapshot.Lines.TakeLast(500)){
            var text=line.Text;
            var rtl=text.EnumerateRunes().FirstOrDefault(r=>System.Text.Rune.IsLetter(r)).Value is >=0x0590 and <=0x08ff;
            lines.Children.Add(new TextBlock { Text=text.Length==0?" ":text, FontFamily=new FontFamily("monospace"), FontSize=15, Foreground=Brushes.White, FlowDirection=rtl?FlowDirection.RightToLeft:FlowDirection.LeftToRight, TextAlignment=rtl?TextAlignment.Right:TextAlignment.Left });
        }
        scroll.ScrollToEnd();
    }
    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if(closing)return;
        e.Cancel=true;closing=true;lifetime.Cancel();
        try {if(reader is not null)await reader;if(session is not null)await session.DisposeAsync();}
        catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex);}
        finally {lifetime.Dispose();Close();}
    }
}
