namespace WillowValley.Core;

/// <summary>Two canonical edges per cell: east and south. No duplicated directional edges.
/// The bounded wear map is saved; rendering revisions are transient and change only at visible thresholds.
/// Walking remains on the existing deterministic A* graph; trails do not modify path costs.</summary>
public static class Footpaths
{
    public const int Size = World.Width * World.Height * 2;
    public const byte MaxWear = 48;
    public static int Level(byte wear) => wear >= 22 ? 3 : wear >= 10 ? 2 : wear >= 3 ? 1 : 0;
    public static int EdgeIndex(Cell a, Cell b)
    {
        if(a.X<0||a.Y<0||a.X>=World.Width||a.Y>=World.Height||b.X<0||b.Y<0||b.X>=World.Width||b.Y>=World.Height||a.Distance(b)!=1)return -1;
        int x=Math.Min(a.X,b.X), y=Math.Min(a.Y,b.Y);
        return (y*World.Width+x)*2+(a.X==b.X?1:0);
    }
    public static (Cell A,Cell B) Edge(int index)
    {
        int cell=index/2;var a=new Cell(cell%World.Width,cell/World.Width);
        return (a,index%2==0?new Cell(a.X+1,a.Y):new Cell(a.X,a.Y+1));
    }
    public static bool CanWear(World world,Cell a,Cell b) => EdgeIndex(a,b)>=0&&world.Walkable(a)&&world.Walkable(b)&&world.Tile(a)!=Terrain.Bridge&&world.Tile(b)!=Terrain.Bridge;
    public static bool Record(World world,Cell a,Cell b)
    {
        if(!CanWear(world,a,b))return false;
        int index=EdgeIndex(a,b);byte before=world.TrailWear[index];
        byte after=(byte)Math.Min(MaxWear,before+1);world.TrailWear[index]=after;
        return Level(before)!=Level(after);
    }
    public static bool Decay(byte[] wear,int amount)
    {
        bool changed=false;amount=Math.Clamp(amount,0,MaxWear);
        for(int i=0;i<wear.Length;i++)
        {
            byte before=wear[i];if(before==0)continue;
            byte after=(byte)Math.Max(0,before-amount);wear[i]=after;
            changed|=Level(before)!=Level(after);
        }
        return changed;
    }
    public static bool Valid(World world)
    {
        if(world.TrailWear==null||world.TrailWear.Length!=Size)return false;
        for(int i=0;i<world.TrailWear.Length;i++)
        {
            byte n=world.TrailWear[i];if(n==0)continue;
            var (a,b)=Edge(i);if(n>MaxWear||!CanWear(world,a,b))return false;
        }
        return true;
    }
}
