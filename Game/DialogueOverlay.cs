using Godot;
using WillowValley.Core;

namespace WillowValley.Game;

/// <summary>Screen-space, limited, readable captions. No effect on the world or RNG.</summary>
public partial class DialogueOverlay : Control
{
    public World WorldModel { get; set; }=null!;
    public LifeView Life { get; set; }=null!;
    public Camera2D Camera { get; set; }=null!;
    public int SelectedId { get; set; }=-1;
    private readonly StyleBoxFlat background=new(){BgColor=new Color("#20342f"),BorderColor=new Color("#b9c5a3"),BorderWidthLeft=1,BorderWidthRight=1,BorderWidthTop=1,BorderWidthBottom=1,CornerRadiusTopLeft=8,CornerRadiusTopRight=8,CornerRadiusBottomLeft=8,CornerRadiusBottomRight=8};
    private static List<string> Wrap(Font font,string text,float max,int size)
    {
        var lines=new List<string>();string current="";
        foreach(var word in text.Split(' ',StringSplitOptions.RemoveEmptyEntries))
        {
            string next=current.Length==0?word:current+" "+word;
            if(current.Length>0&&font.GetStringSize(next,HorizontalAlignment.Left,-1,size).X>max){lines.Add(current);current=word;}else current=next;
        }
        if(current.Length>0)lines.Add(current);return lines;
    }
    public override void _Draw()
    {
        if(WorldModel==null||Life==null||Camera==null||Camera.Zoom.X<.72f)return;
        Vector2 viewport=GetViewportRect().Size;
        float left=288,right=viewport.X-306;
        if(right-left<286||viewport.Y<410)return;
        var font=ThemeDB.FallbackFont;
        // Two captions at most, selected resident first. Only actual, ongoing nearby exchanges.
        var active=WorldModel.Conversations.Where(c=>WorldModel.Tick-c.Tick<=SocialLife.VisibleTicks).OrderByDescending(c=>c.Involves(SelectedId)).ThenByDescending(c=>c.Tick);
        var used=new List<Rect2>();
        foreach(var c in active)
        {
            var a=WorldModel.People.Find(p=>p.Id==c.SpeakerId);var b=WorldModel.People.Find(p=>p.Id==c.ListenerId);
            if(a==null||b==null||a.Action!=Activity.Chat||b.Action!=Activity.Chat||a.LastConversationTick!=c.Tick||b.LastConversationTick!=c.Tick)continue;
            Vector2 at=Life.GetGlobalTransformWithCanvas()*((Life.PositionOf(a)+Life.PositionOf(b))/2);
            if(at.X<left||at.X>right||at.Y<160||at.Y>viewport.Y-55)continue;
            const int fs=13;const float width=280;
            var linesA=Wrap(font,c.Speaker+": "+c.Line,width-22,fs);var linesB=Wrap(font,c.Listener+": "+c.Reply,width-22,fs);
            float height=30+17*(linesA.Count+linesB.Count);
            Vector2 pos=new(Mathf.Clamp(at.X-width/2,left,right-width),at.Y-height-30);
            if(pos.Y<106)pos.Y=at.Y+18;
            if(pos.Y+height>viewport.Y-54)continue;
            var rect=new Rect2(pos,new Vector2(width,height));if(used.Any(r=>r.Grow(9).Intersects(rect)))continue;
            DrawStyleBox(background,rect);
            DrawString(font,pos+new Vector2(11,18),SocialLife.TopicName(c.Topic),HorizontalAlignment.Left,width-22,12,new Color("#d7c48f"));
            float y=35;
            foreach(var line in linesA){DrawString(font,pos+new Vector2(11,y),line,HorizontalAlignment.Left,width-22,fs,new Color("#f8ecd6"));y+=17;}
            foreach(var line in linesB){DrawString(font,pos+new Vector2(11,y),line,HorizontalAlignment.Left,width-22,fs,new Color("#b7d7ca"));y+=17;}
            used.Add(rect);if(used.Count>=2)break;
        }
    }
}
