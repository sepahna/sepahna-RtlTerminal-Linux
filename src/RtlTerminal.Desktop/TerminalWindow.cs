using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using RtlTerminal.Linux;
namespace RtlTerminal.Desktop;
public sealed class TerminalWindow : Window
{
    private readonly TerminalBuffer buffer=new(100,30);
    private readonly TerminalSurface surface=new();
    private readonly TextBlock status=new(){Text="Starting shell…"};
    private readonly CancellationTokenSource lifetime=new();
    private LinuxPtySession? session;
    private Task? reader;
    private bool closing;
    private int columns=100,rows=30;
    public TerminalWindow()
    {
        Title="RtlTerminal Linux — interactive preview";
        Width=1000;Height=680;MinWidth=500;MinHeight=350;
        var root=new Grid{RowDefinitions=new RowDefinitions("Auto,*,Auto"),Margin=new Thickness(12)};
        root.Children.Add(new TextBlock{Text="RTL TERMINAL / LINUX",FontSize=20,FontWeight=FontWeight.Bold,Margin=new Thickness(0,0,0,8)});
        Grid.SetRow(surface,1);root.Children.Add(surface);
        Grid.SetRow(status,2);root.Children.Add(status);Content=root;
        surface.KeyDown+=OnKey;
        surface.TextInput+=async (_,e)=>{if(!string.IsNullOrEmpty(e.Text)){e.Handled=true;surface.FollowTail();await Send(e.Text);}};
        surface.PointerPressed+=async (_,e)=>{
            surface.Focus();
            var point=e.GetCurrentPoint(surface);
            int button=point.Properties.IsLeftButtonPressed?0:point.Properties.IsMiddleButtonPressed?1:point.Properties.IsRightButtonPressed?2:-1;
            if(button>=0)await Mouse(button,point.Position,false);
        };
        surface.PointerReleased+=async (_,e)=>{
            int button=e.InitialPressMouseButton switch{MouseButton.Left=>0,MouseButton.Middle=>1,MouseButton.Right=>2,_=>-1};
            if(button>=0)await Mouse(button,e.GetPosition(surface),true);
        };
        surface.PointerWheelChanged+=async (_,e)=>{
            if(surface.Modes.MouseTrackingMode!=0 && !e.KeyModifiers.HasFlag(KeyModifiers.Shift))await Mouse(e.Delta.Y>0?64:65,e.GetPosition(surface),false);
            else surface.Scroll(e.Delta.Y>0?3:-3);
            e.Handled=true;
        };
        surface.SizeChanged+=async (_,_)=>await Resize();
        Opened+=(_,_)=>Start();
        Closing+=OnClosing;
    }
    private void Start()
    {
        try{
            var shell=Environment.GetEnvironmentVariable("SHELL");
            if(string.IsNullOrWhiteSpace(shell)||!File.Exists(shell))shell="/bin/bash";
            columns=Math.Max(10,(int)(surface.Bounds.Width/TerminalSurface.CellWidth));
            rows=Math.Max(5,(int)(surface.Bounds.Height/TerminalSurface.CellHeight));
            buffer.Resize(columns,rows);
            session=new LinuxPtySession(Path.Combine(AppContext.BaseDirectory,"rtl-pty"),shell,new[]{"-i"},columns,rows);
            status.Text="Connected · "+shell+" · "+columns+" × "+rows;
            reader=ReadLoop(session);surface.Focus();
        }catch(Exception ex){status.Text=ex.Message;}
    }
    private async Task Resize()
    {
        if(session is null||closing)return;
        int c=Math.Clamp((int)(surface.Bounds.Width/TerminalSurface.CellWidth),10,500);
        int r=Math.Clamp((int)(surface.Bounds.Height/TerminalSurface.CellHeight),5,200);
        if(c==columns&&r==rows)return;
        columns=c;rows=r;surface.Update(buffer.Resize(c,r));
        try{await session.ResizeAsync(c,r,lifetime.Token);if(!closing)status.Text="Connected · "+c+" × "+r;}
        catch(Exception ex){if(!closing)status.Text=ex.Message;}
    }
    private async Task Send(string value)
    {
        if(session is null||closing)return;
        try{await session.SendAsync(value,lifetime.Token);}
        catch(Exception ex){if(!closing)status.Text=ex.Message;}
    }
    private async Task Mouse(int button,Point point,bool release)
    {
        var mode=surface.Modes;
        if(mode.MouseTrackingMode==0)return;
        int x=Math.Clamp((int)(point.X/TerminalSurface.CellWidth)+1,1,columns);
        int y=Math.Clamp((int)(point.Y/TerminalSurface.CellHeight)+1,1,rows);
        if(mode.SgrMouse)await Send($"\x1b[<{button};{x};{y}{(release?'m':'M')}");
        else if(x<=95&&y<=95)await Send("\x1b[M"+(char)(32+(release?3:button))+(char)(32+x)+(char)(32+y));
    }
    private async void OnKey(object? sender,KeyEventArgs e)
    {
        var ctrl=e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var shift=e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        var mode=surface.Modes;
        if(shift&&e.Key is Key.PageUp or Key.PageDown){surface.Scroll(e.Key==Key.PageUp?rows:-rows);e.Handled=true;return;}
        if(ctrl&&shift&&e.Key==Key.V){
            e.Handled=true;
            try{var text=Clipboard is null?null:await Clipboard.GetTextAsync();if(!string.IsNullOrEmpty(text)){text=text.Replace("\x1b","");await Send(mode.BracketedPaste?"\x1b[200~"+text+"\x1b[201~":text);}}
            catch(Exception ex){status.Text=ex.Message;}return;
        }
        string? value=null;
        if(ctrl&&e.Key>=Key.A&&e.Key<=Key.Z)value=((char)(1+(int)e.Key-(int)Key.A)).ToString();
        else {
            var prefix=mode.ApplicationCursorKeys?"\x1bO":"\x1b[";
            value=e.Key switch{
                Key.Enter=>"\r",Key.Back=>"\x7f",Key.Tab=>shift?"\x1b[Z":"\t",Key.Escape=>"\x1b",
                Key.Up=>prefix+"A",Key.Down=>prefix+"B",Key.Right=>prefix+"C",Key.Left=>prefix+"D",
                Key.Home=>"\x1b[H",Key.End=>"\x1b[F",Key.Delete=>"\x1b[3~",Key.Insert=>"\x1b[2~",
                Key.PageUp=>"\x1b[5~",Key.PageDown=>"\x1b[6~",
                Key.F1=>"\x1bOP",Key.F2=>"\x1bOQ",Key.F3=>"\x1bOR",Key.F4=>"\x1bOS",
                Key.F5=>"\x1b[15~",Key.F6=>"\x1b[17~",Key.F7=>"\x1b[18~",Key.F8=>"\x1b[19~",
                Key.F9=>"\x1b[20~",Key.F10=>"\x1b[21~",Key.F11=>"\x1b[23~",Key.F12=>"\x1b[24~",_=>null};
        }
        if(value is not null){e.Handled=true;surface.FollowTail();await Send(value);}
    }
    private async Task ReadLoop(LinuxPtySession current)
    {
        try{
            var chunk=new char[4096];
            while(!lifetime.IsCancellationRequested){
                int n=await current.ReadAsync(chunk,lifetime.Token).ConfigureAwait(false);
                if(n==0)break;
                var snapshot=buffer.Process(new string(chunk,0,n));
                foreach(var response in snapshot.Responses)await current.SendAsync(response,lifetime.Token).ConfigureAwait(false);
                await Dispatcher.UIThread.InvokeAsync(()=>{if(!closing)surface.Update(snapshot);});
            }
            if(!closing){int exit=await current.WaitForExitAsync(lifetime.Token);await Dispatcher.UIThread.InvokeAsync(()=>status.Text="Shell exited: "+exit);}
        }catch(OperationCanceledException){}catch(Exception ex){if(!closing)await Dispatcher.UIThread.InvokeAsync(()=>status.Text=ex.Message);}
    }
    private async void OnClosing(object? sender,WindowClosingEventArgs e)
    {
        if(closing)return;
        e.Cancel=true;closing=true;lifetime.Cancel();
        try{if(reader is not null)await reader;if(session is not null)await session.DisposeAsync();}
        catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex);}
        finally{lifetime.Dispose();Close();}
    }
}
