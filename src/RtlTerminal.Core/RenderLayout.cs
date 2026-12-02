using System.Globalization;
using System.Text;
namespace RtlTerminal;
public sealed record RenderSegment(string Text, TerminalStyle Style, int Column, int Width, bool RightToLeft);
public static class RenderLayout
{
    public static int CellWidth(string text)
    {
        int width=0;
        var elements=StringInfo.GetTextElementEnumerator(text);
        while(elements.MoveNext()) {
            var element=elements.GetTextElement();
            int w=0;
            foreach(var rune in element.EnumerateRunes()) w=Math.Max(w,TerminalBuffer.GetCellWidth(rune));
            width+=w;
        }
        return width;
    }
    public static IReadOnlyList<RenderSegment> Build(TerminalLine line, bool grid, int columns)
    {
        var result=new List<RenderSegment>();
        var column=0;
        var rtl=SmartRtl.FirstStrongRtl(line.Text);
        if(!grid && rtl) column=Math.Max(0,columns-line.CellLength);
        foreach(var run in line.Runs){
            var spans=grid?SmartRtl.GetFixedGridSpans(run.Text):SmartRtl.GetDirectionalSpans(run.Text,rtl);
            foreach(var span in spans){
                var text=run.Text.Substring(span.Start,span.Length);
                int width=CellWidth(text);
                result.Add(new(text,run.Style,column,width,span.IsRightToLeft));
                column+=width;
            }
        }
        return result;
    }
}
