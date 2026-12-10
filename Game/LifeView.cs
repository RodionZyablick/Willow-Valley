using Godot;
using WillowValley.Core;

namespace WillowValley.Game;

/// <summary>Per-frame presentation; never mutates simulation state.</summary>
public partial class LifeView : Node2D
{
    public World WorldModel { get; set; }=null!;
    public float Blend { get; set; }=1;
    public float Clock { get; set; }
    public int SelectedId { get; set; }=-1;
    private static Color C(string hex)=>new(hex);
    private static Vector2 V(float x,float y)=>new(x,y);
    public Vector2 PositionOf(Person p)
    {
        var pos=TerrainView.Center(p.Previous).Lerp(TerrainView.Center(p.Position),Blend);
        // Stable offsets make several residents on one cell distinguishable.
        if(p.Action==Activity.Build&&p.PathIndex>=p.Path.Count&&p.Previous==p.Position)
            return pos+V(p.Id%2==0?-18:20,11+(p.Id%3)*3);
        return pos+V((p.Id%5-2)*2.5f,((p.Id/5)%5-2)*2.2f);
    }
    public override void _Draw()
    {
        if(WorldModel==null)return;
        for(int y=0;y<World.Height;y++)for(int x=0;x<World.Width;x++)
        {
            var c=new Cell(x,y);if(WorldModel.Tile(c)!=Terrain.Water||TerrainView.Hash(x,y,5)%4!=0)continue;
            var p=TerrainView.Center(c)+V(Mathf.Sin(Clock*.8f+y)*6,Mathf.Sin(Clock*.6f+x)*5);DrawLine(p-V(5,0),p+V(5,0),new Color(.63f,.82f,.81f,.5f),1.3f,true);
        }
        var climate=WorldModel.Atmosphere;bool night=climate.Daylight<.25;
        foreach(var v in WorldModel.Villages)foreach(var b in v.Buildings)
        {
            var p=TerrainView.Center(b.Cell);
            if(b.Kind==BuildingKind.Workshop||b.Kind==BuildingKind.House)
            {
                for(int j=0;j<3;j++){float age=(Clock*.33f+j/3f)%1;DrawCircle(p+V(8+age*(7+(float)climate.Wind*24),-57-age*22),2+age*3,new Color(.88f,.88f,.8f,(1-age)*.28f));}
            }
        }
        var selected=WorldModel.People.Find(p=>p.Id==SelectedId);
        if(selected!=null)
        {
            var p=PositionOf(selected);
            DrawCircle(p,10,C("#f5e1a7"),false,1.2f,true);
            DrawString(ThemeDB.FallbackFont,p+V(-50,-22),selected.Name,HorizontalAlignment.Center,100,12,C("#fff3d0"));
        }
        // Distant birds circle over the valley without affecting simulation.
        if(!night&&WorldModel.CurrentWeather==Weather.Clear)for(int i=0;i<Math.Min(7,WorldModel.MigratingBirds);i++)
        {
            float x=(Clock*13+i*163)%TerrainView.MapSize.X,y=200+i*158+Mathf.Sin(Clock*.6f+i)*36;var p=V(x,y);float wing=2+Mathf.Sin(Clock*5+i)*2;DrawLine(p-V(5,wing),p,C("#4b625b"),1.4f);DrawLine(p,p+V(5,-wing),C("#4b625b"),1.4f);
        }
    }
}
