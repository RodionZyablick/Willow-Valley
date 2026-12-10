using Godot;
using WillowValley.Core;
namespace WillowValley.Game;

public partial class GroundAtmosphere : Node2D
{
    public World WorldModel {get;set;}=null!;
    public float Wetness {get;set;}
    public float Snow {get;set;}
    public float Clock {get;set;}
    private World? cachedWorld;
    private readonly List<(Vector2 At,Vector2[] Shape,int Phase)> patches=new();
    public override void _Draw()
    {
        if(WorldModel==null)return;
        if(!ReferenceEquals(cachedWorld,WorldModel))
        {
            patches.Clear();cachedWorld=WorldModel;
            foreach(var v in WorldModel.Villages)for(int i=0;i<24;i++)
            {
                uint h=TerrainView.Hash(i,v.Id,WorldModel.Seed);var c=new Cell(v.Center.X+(int)(h%15)-7,v.Center.Y+(int)((h>>8)%15)-7);
                if(!WorldModel.Inside(c)||WorldModel.Tile(c)!=Terrain.Meadow)continue;
                var at=TerrainView.Center(c)+new Vector2((int)((h>>16)%19)-9,(int)((h>>22)%19)-9);
                patches.Add((at,new Vector2[]{at+new Vector2(-9,1),at+new Vector2(-5,-3),at+new Vector2(5,-3),at+new Vector2(10,0),at+new Vector2(5,4),at+new Vector2(-5,4)},i));
            }
        }
        foreach(var (at,shape,i) in patches)
        {
            float a=Mathf.Clamp((Wetness-.28f)*1.4f,0,1);
            if(a>0)
            {
                DrawColoredPolygon(shape,new Color(.31f,.48f,.53f,a*.62f));
                DrawLine(at-new Vector2(5,1),at+new Vector2(6,-1),new Color(.75f,.86f,.88f,a*.40f),1);
                if(WorldModel.CurrentWeather is Weather.Rain or Weather.Storm){float r=(Clock*.9f+i*.21f)%1;DrawArc(at,1+r*5,0,Mathf.Tau,10,new Color(.78f,.87f,.90f,a*(1-r)*.48f),1,true);}
            }
            if(Snow>.15f)DrawRect(new Rect2(at-new Vector2(8,3),new Vector2(16,6)),new Color(.92f,.96f,1,(Snow-.15f)*.43f));
        }
    }
}
