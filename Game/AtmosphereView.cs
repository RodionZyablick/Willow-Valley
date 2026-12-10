using Godot;
using WillowValley.Core;
namespace WillowValley.Game;

/// <summary>Camera-local weather with smooth changes and a fixed particle budget.</summary>
public partial class AtmosphereView : Node2D
{
    public World WorldModel {get;set;}=null!;
    public Camera2D Camera {get;set;}=null!;
    public float Clock {get;set;}
    private float rain,snow,fog,wind;
    private Texture2D haze=null!;
    public override void _Ready(){haze=GD.Load<Texture2D>("res://assets/art/glow.png");TextureFilter=TextureFilterEnum.Linear;}
    public void UpdateWeather(float delta)
    {
        var c=WorldModel.Atmosphere;var w=WorldModel.CurrentWeather;bool frozen=Climate.Snowing(WorldModel.Season,w);
        float t=1-Mathf.Exp(-delta*1.4f);
        rain=Mathf.Lerp(rain,frozen?0:(float)c.Precipitation,t);snow=Mathf.Lerp(snow,frozen?(float)c.Precipitation:0,t);
        fog=Mathf.Lerp(fog,w==Weather.Fog?.8f:w==Weather.Storm?.32f:w==Weather.Rain?.14f:0,t);
        wind=Mathf.Lerp(wind,(float)c.Wind,t);QueueRedraw();
    }
    public override void _Draw()
    {
        if(WorldModel==null||Camera==null)return;
        var size=GetViewportRect().Size/Camera.Zoom;
        var view=new Rect2(Camera.GetScreenCenterPosition()-size*.5f,size);float w=size.X,h=size.Y;
        if(w<1||h<1)return;
        for(int i=0;i<260;i++)
        {
            uint seed=TerrainView.Hash(i,WorldModel.Seed,107);float rx=(seed%65521)/65521f,ry=((seed>>16)%65521)/65521f;
            if(rain>.015f&&i<260*rain)
            {
                var p=view.Position+new Vector2((rx*w+Clock*(35+wind*110))%w,(ry*h+Clock*300)%h);
                DrawLine(p,p+new Vector2(3+wind*8,12+wind*8),new Color(.77f,.89f,1,.35f*rain+.09f),1.2f,true);
            }
            if(snow>.015f&&i<230*snow)
            {
                var p=view.Position+new Vector2((rx*w+Clock*(8+wind*20)+12*(1+Mathf.Sin(Clock*.8f+i)))%w,(ry*h+Clock*(14+rx*16))%h);
                DrawCircle(p,rx>.7f?1.8f:1f,new Color(.98f,.99f,1,.65f*snow+.18f));
            }
        }
        if(fog>.01f&&haze!=null)for(int i=0;i<5;i++)
        {
            float x=view.Position.X+w*(i*.25f-.2f)+Mathf.Sin(Clock*.19f+i)*w*.15f;
            float y=view.Position.Y+h*(.12f+i*.19f)+Mathf.Sin(Clock*.12f+i)*h*.08f;
            DrawTextureRect(haze,new Rect2(x,y,w*.85f,h*.6f),false,new Color(.83f,.90f,.90f,fog*.20f));
        }
        if(WorldModel.Season==2&&wind>.1f)for(int i=0;i<32;i++)
        {
            uint hash=TerrainView.Hash(i,WorldModel.Seed,203);float x=((hash%8192)/8192f*w+Clock*(12+wind*45))%w;
            float y=(((hash>>13)%8192)/8192f*h+Clock*15+Mathf.Sin(Clock*1.1f+i)*6+h)%h;
            DrawRect(new Rect2(view.Position+new Vector2(x,y),new Vector2(2,1)),new Color(.91f,.55f,.24f,.64f));
        }
        if(WorldModel.Season==1&&WorldModel.Atmosphere.Daylight<.38&&rain<.1f)for(int i=0;i<24;i++)
        {
            uint hash=TerrainView.Hash(i,WorldModel.Seed,305);var p=view.Position+new Vector2((hash%8192)/8192f*w+Mathf.Sin(Clock*.47f+i)*10,((hash>>13)%8192)/8192f*h+Mathf.Cos(Clock*.51f+i)*7);
            float alpha=.15f+.48f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(Clock*1.5f+i*1.71f)),2);DrawCircle(p,1.15f,new Color(.97f,1,.56f,alpha));
        }
    }
}
