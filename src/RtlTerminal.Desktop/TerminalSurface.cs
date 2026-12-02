using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using RtlTerminal;
namespace RtlTerminal.Desktop;
public sealed class TerminalSurface : Control
{
    public const double CellWidth=9, CellHeight=20;
    private TerminalSnapshot? snapshot;
    public TerminalSurface(){Focusable=true;ClipToBounds=true;}
    public void Update(TerminalSnapshot value){snapshot=value;InvalidateVisual();}
    private static IBrush BrushFor(TerminalColor color)=>new SolidColorBrush(Color.FromRgb(color.Red,color.Green,color.Blue));
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        context.FillRectangle(BrushFor(TerminalBuffer.DefaultBackground),new Rect(Bounds.Size));
        if(snapshot is not {} s)return;
        int rows=Math.Max(1,(int)(Bounds.Height/CellHeight));
        int first=Math.Max(0,s.Lines.Count-rows);
        bool grid=s.Modes.AlternateScreen||s.PreserveTuiGrid;
        for(int i=first;i<s.Lines.Count;i++){
            double y=(i-first)*CellHeight;
            foreach(var segment in RenderLayout.Build(s.Lines[i],grid,s.Columns)){
                var style=segment.Style;
                var fg=style.Foreground??TerminalBuffer.DefaultForeground;
                var bg=style.Background??TerminalBuffer.DefaultBackground;
                if(style.Inverse)(fg,bg)=(bg,fg);
                double x=segment.Column*CellWidth,w=segment.Width*CellWidth;
                context.FillRectangle(BrushFor(bg),new Rect(x,y,w,CellHeight));
                if(style.Hidden||segment.Text.Length==0)continue;
                var brush=BrushFor(fg);
                var typeface=new Typeface(new FontFamily("monospace"),style.Italic?FontStyle.Italic:FontStyle.Normal,style.Bold?FontWeight.Bold:FontWeight.Normal);
                var formatted=new FormattedText(segment.Text,System.Globalization.CultureInfo.CurrentCulture,segment.RightToLeft?FlowDirection.RightToLeft:FlowDirection.LeftToRight,typeface,15,brush);
                using(context.PushClip(new Rect(x,y,w,CellHeight))){
                    context.DrawText(formatted,new Point(segment.RightToLeft?x+Math.Max(0,w-formatted.Width):x,y));
                    if(style.Underline)context.DrawLine(new Pen(brush),new Point(x,y+18),new Point(x+w,y+18));
                    if(style.Strikethrough)context.DrawLine(new Pen(brush),new Point(x,y+10),new Point(x+w,y+10));
                }
            }
        }
        if(s.CursorVisible&&s.CursorRow>=first){
            var x=s.CursorColumn*CellWidth;
            if(!grid&&s.CursorRow<s.Lines.Count){
                var line=s.Lines[s.CursorRow];
                var segments=RenderLayout.Build(line,false,s.Columns);
                int logical=0;
                foreach(var seg in segments){
                    if(s.CursorColumn>=logical&&s.CursorColumn<logical+seg.Width){
                        int offset=s.CursorColumn-logical;
                        x=(seg.Column+(seg.RightToLeft?seg.Width-1-offset:offset))*CellWidth;break;
                    }
                    logical+=seg.Width;
                }
            }
            context.FillRectangle(Brushes.White,new Rect(x,(s.CursorRow-first)*CellHeight+2,2,CellHeight-4));
        }
    }
}
