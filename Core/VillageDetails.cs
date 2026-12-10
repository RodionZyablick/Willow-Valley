namespace WillowValley.Core;

public enum DetailKind { Fence, Flowers, Bench, Well, Lantern, Crates, Scarecrow, Logs }
/// <summary>Cosmetic details anchored to the owner's plot, not extra collision obstacles or resources.
/// Keep the center of the plot open for arrivals. Reproducible without advancing the simulation RNG.</summary>
public readonly record struct VillageDetail(Cell Cell,int OffsetX,int OffsetY,DetailKind Kind);
public static class VillageDetails
{
    public static IEnumerable<VillageDetail> Create(World world)
    {
        foreach(var village in world.Villages)
        foreach(var b in village.Buildings)
        {
            uint hash=unchecked((uint)(b.Cell.X*73856093^b.Cell.Y*19349663^world.Seed));
            int side=(hash&1)==0?1:-1;
            switch(b.Kind)
            {
                case BuildingKind.House:
                    yield return new(b.Cell,-23,13,DetailKind.Fence);
                    yield return new(b.Cell,23,13,DetailKind.Fence);
                    yield return new(b.Cell,side*23,0,(hash%3)==0?DetailKind.Logs:DetailKind.Flowers);
                    break;
                case BuildingKind.Hall:
                    yield return new(b.Cell,-26,12,DetailKind.Well);
                    yield return new(b.Cell,26,10,DetailKind.Lantern);
                    yield return new(b.Cell,24,27,DetailKind.Bench);
                    break;
                case BuildingKind.Market:
                    yield return new(b.Cell,-24,8,DetailKind.Crates);
                    yield return new(b.Cell,24,10,DetailKind.Lantern);
                    break;
                case BuildingKind.Workshop:
                    yield return new(b.Cell,-24,10,DetailKind.Logs);
                    yield return new(b.Cell,24,10,DetailKind.Crates);
                    break;
                case BuildingKind.Farm:
                    yield return new(b.Cell,-24,13,DetailKind.Fence);
                    yield return new(b.Cell,24,13,DetailKind.Fence);
                    yield return new(b.Cell,22,-12,DetailKind.Scarecrow);
                    break;
                case BuildingKind.Garden:
                    yield return new(b.Cell,-23,13,DetailKind.Bench);
                    yield return new(b.Cell,23,13,DetailKind.Flowers);
                    yield return new(b.Cell,24,-12,DetailKind.Lantern);
                    break;
            }
        }
    }
    public static IEnumerable<(int X,int Y,BuildingKind Kind)> InitialPlots(int village,int seed)
    {
        var plots=new (int X,int Y,BuildingKind Kind)[]{(0,0,BuildingKind.Hall),(-3,-2,BuildingKind.House),(1,-3,BuildingKind.House),(-2,3,BuildingKind.House),(3,2,BuildingKind.House),(-5,1,BuildingKind.Farm),(5,-1,BuildingKind.Farm),(1,4,BuildingKind.Market),(-2,-5,BuildingKind.Workshop)};
        int turn=(int)(unchecked((uint)seed+(uint)village)%4);
        foreach(var (px,py,kind) in plots)
        {
            int x=px,y=py;for(int i=0;i<turn;i++)(x,y)=(-y,x);
            yield return (x,y,kind);
        }
    }
}
