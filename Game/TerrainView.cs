using Godot;
using WillowValley.Core;

namespace WillowValley.Game;

/// <summary>Static ground atlas; never draws tall props, which share the NPC depth layer.</summary>
public partial class TerrainView : Node2D
{
    public const float TileSize=32f;
    public World WorldModel { get; set; }=null!;
    public static Vector2 Center(Cell c)=>new((c.X+.5f)*TileSize,(c.Y+.5f)*TileSize);
    public static Vector2 MapSize=>new(World.Width*TileSize,World.Height*TileSize);
    private Texture2D ground=null!;
    public override void _Ready(){ground=GD.Load<Texture2D>("res://assets/art/ground.png");TextureFilter=TextureFilterEnum.Nearest;}
    public static uint Hash(int x,int y,int salt)
    {
        uint n=unchecked((uint)(x*73856093^y*19349663^salt*83492791));n^=n>>16;n*=0x7feb352du;n^=n>>15;n*=0x846ca68bu;return n^(n>>16);
    }
    public override void _Draw()
    {
        if(WorldModel==null||ground==null)return;
        int season=WorldModel.Season;
        for(int y=0;y<World.Height;y++)for(int x=0;x<World.Width;x++)
        {
            var c=new Cell(x,y);var t=WorldModel.Tile(c);uint h=Hash(x,y,WorldModel.Seed);
            int variant=t switch{Terrain.Water=>6,Terrain.Bridge=>7,Terrain.Sand=>5,Terrain.Forest=>4,_=>(int)(h%4)};
            var p=new Vector2(x*TileSize,y*TileSize);
            DrawTextureRectRegion(ground,new Rect2(p,new Vector2(32,32)),new Rect2(variant*32,season*32,32,32));
            if(t==Terrain.Water)
            {
                var bank=new Color("#95b9a2");
                if(x>0&&(WorldModel.Tile(new Cell(x-1,y)) is Terrain.Sand or Terrain.Meadow))DrawRect(new Rect2(p,new Vector2(2,32)),bank);
                if(x<World.Width-1&&(WorldModel.Tile(new Cell(x+1,y)) is Terrain.Sand or Terrain.Meadow))DrawRect(new Rect2(p+new Vector2(30,0),new Vector2(2,32)),bank);
            }
        }
    }
}
