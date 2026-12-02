using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using RtlTerminal;
namespace RtlTerminal.Desktop;
public sealed class TerminalSurface : Control
{
    public const double CellWidth=9, CellHeight=20;
    private TerminalSnapshot? snapshot;
    private int scrollOffset;
    private readonly Dictionary<TerminalColor,IBrush> brushes=new();
    private readonly Dictionary<(TerminalLine,bool,int),IReadOnlyList<RenderSegment>> layouts=new();
    public TerminalModes Modes=>snapshot?.Modes??default;
    public void Scroll(int delta){if(snapshot is not {} s||s.Modes.AlternateScreen)return;scrollOffset=Math.Clamp(scrollOffset+delta,0,Math.Max(0,s.ScrollbackCount));InvalidateVisual();}
    public void FollowTail(){scrollOffset=0;InvalidateVisual();}
    private IReadOnlyList<RenderSegment> Layout(TerminalLine line,bool grid,int columns){var key=(line,grid,columns);if(layouts.TryGetValue(key,out var result))return result;if(layouts.Count>=512)layouts.Clear();return layouts[key]=RenderLayout.Build(line,grid,columns);}
    public TerminalSurface(){Focusable=true;ClipToBounds=true;}
    public void Update(TerminalSnapshot value){if(snapshot is {} old && scrollOffset>0)scrollOffset=Math.Clamp(scrollOffset+(int)Math.Clamp(value.ScrollbackStartIndex-old.ScrollbackStartIndex+value.ScrollbackCount-old.ScrollbackCount,0,10000),0,value.ScrollbackCount);if(value.Modes.AlternateScreen)scrollOffset=0;snapshot=value;InvalidateVisual();}
    private IBrush BrushFor(TerminalColor color){if(brushes.TryGetValue(color,out var b))return b;if(brushes.Count>=512)brushes.Clear();return brushes[color]=new SolidColorBrush(Color.FromRgb(color.Red,color.Green,color.Blue));}
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        context.FillRectangle(BrushFor(TerminalBuffer.DefaultBackground),new Rect(Bounds.Size));
        if(snapshot is not {} s)return;
        int rows=Math.Max(1,(int)(Bounds.Height/CellHeight));
        int first=Math.Max(0,s.Lines.Count-rows-scrollOffset);
        int last=Math.Min(s.Lines.Count,first+rows);
        bool grid=s.Modes.AlternateScreen||s.PreserveTuiGrid;
        for(int i=first;i<last;i++){
            double y=(i-first)*CellHeight;
            foreach(var segment in Layout(s.Lines[i],grid,s.Columns)){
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
        if(s.CursorVisible&&scrollOffset==0&&s.CursorRow>=first&&s.CursorRow<last){
            var x=s.CursorColumn*CellWidth;
            if(s.CursorRow<s.Lines.Count)x=RenderLayout.CursorColumn(Layout(s.Lines[s.CursorRow],grid,s.Columns),s.CursorColumn)*CellWidth;
            context.FillRectangle(Brushes.White,new Rect(x,(s.CursorRow-first)*CellHeight+2,2,CellHeight-4));
        }
    }
}
