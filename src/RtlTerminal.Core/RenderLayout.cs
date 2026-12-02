using System.Globalization;
using System.Text;
namespace RtlTerminal;
public sealed record RenderSegment(string Text, TerminalStyle Style, int Column, int Width, bool RightToLeft, int LogicalColumn);
public static class RenderLayout
{
    public static int CellWidth(string text)
    {
        int width=0;
        var elements=StringInfo.GetTextElementEnumerator(text);
        while(elements.MoveNext()){
            int w=0;
            foreach(var rune in elements.GetTextElement().EnumerateRunes())w=Math.Max(w,TerminalBuffer.GetCellWidth(rune));
            width+=w;
        }
        return width;
    }
    public static IReadOnlyList<RenderSegment> Build(TerminalLine line,bool grid,int columns)
    {
        var result=new List<RenderSegment>();
        var text=line.Text;
        if(text.Length==0)return result;
        bool rtl=SmartRtl.FirstStrongRtl(text);
        var spans=grid?SmartRtl.GetFixedGridSpans(text):SmartRtl.GetDirectionalSpans(text,rtl);
        var styles=new List<(int Start,int End,TerminalStyle Style)>();
        int offset=0;
        foreach(var run in line.Runs){styles.Add((offset,offset+run.Text.Length,run.Style));offset+=run.Text.Length;}
        int col=!grid&&rtl?Math.Max(0,columns-line.CellLength):0;
        foreach(var span in !grid&&rtl?spans.Reverse():spans){
            var parts=styles.Where(s=>s.Start<span.Start+span.Length&&s.End>span.Start);
            foreach(var style in span.IsRightToLeft?parts.Reverse():parts){
                int start=Math.Max(style.Start,span.Start),end=Math.Min(style.End,span.Start+span.Length);
                var part=text[start..end];int width=CellWidth(part);
                result.Add(new(part,style.Style,col,width,span.IsRightToLeft,CellWidth(text[..start])));
                col+=width;
            }
        }
        return result;
    }
    public static int CursorColumn(IReadOnlyList<RenderSegment> segments,int logical)
    {
        foreach(var s in segments)
            if(logical>=s.LogicalColumn&&logical<s.LogicalColumn+s.Width)
                return s.Column+(s.RightToLeft?s.Width-1-(logical-s.LogicalColumn):logical-s.LogicalColumn);
        return logical;
    }
}
