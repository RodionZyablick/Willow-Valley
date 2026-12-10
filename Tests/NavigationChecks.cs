using WillowValley.Core;

// Independent reference A*, copied from the previous version's semantics.
// Exact path comparison matters: changed equal-cost routes change the simulation.
internal static class NavigationChecks
{
    private static void Check(bool value,string text)
    {
        if(!value)throw new Exception("Navigation: "+text);
    }
    private static readonly Cell[] Directions={new(1,0),new(0,1),new(-1,0),new(0,-1)};
    private static List<Cell>? Reference(World world,Cell start,Cell goal)
    {
        if(!world.Walkable(start)||!world.Walkable(goal))return null;
        if(start==goal)return new();
        var open=new PriorityQueue<(Cell Cell,int Cost),(int Priority,int Sequence)>();
        var cost=new Dictionary<Cell,int>{{start,0}};
        var parent=new Dictionary<Cell,Cell>();int sequence=0;
        open.Enqueue((start,0),(start.Distance(goal),sequence++));
        while(open.TryDequeue(out var current,out _))
        {
            if(cost[current.Cell]!=current.Cost)continue;
            if(current.Cell==goal)
            {
                var result=new List<Cell>();
                for(var c=goal;c!=start;c=parent[c])result.Add(c);
                result.Reverse();return result;
            }
            foreach(var d in Directions)
            {
                var c=new Cell(current.Cell.X+d.X,current.Cell.Y+d.Y);
                if(!world.Walkable(c))continue;
                int n=current.Cost+1;
                if(cost.TryGetValue(c,out var old)&&old<=n)continue;
                cost[c]=n;parent[c]=current.Cell;
                open.Enqueue((c,n),(n+c.Distance(goal),sequence++));
            }
        }
        return null;
    }
    internal static void Run()
    {
        foreach(int seed in new[]{0,42,-99,24017})
        {
            var world=World.Create(seed);var router=new Pathfinder(world);var rng=new Random(seed);
            for(int i=0;i<256;i++)
            {
                var a=new Cell(rng.Next(World.Width),rng.Next(World.Height));
                var b=new Cell(rng.Next(World.Width),rng.Next(World.Height));
                var expected=Reference(world,a,b);var actual=router.Find(a,b);
                Check(expected==null?actual==null:actual!=null&&expected.SequenceEqual(actual),"exact legacy route");
                actual?.Clear(); // mutate caller's list, not the cached array
                actual=router.Find(a,b);
                Check(expected==null?actual==null:actual!=null&&expected.SequenceEqual(actual),"cache returns independent lists");
            }
        }
        // An immutable artificial map with a solid wall tests failure caching.
        var split=World.Create(12);
        Array.Fill(split.Tiles,Terrain.Meadow);
        for(int y=0;y<World.Height;y++)split.Tiles[split.Index(new Cell(36,y))]=Terrain.Water;
        var disconnected=new Pathfinder(split);
        Check(disconnected.Find(new Cell(1,1),new Cell(60,1))==null,"unreachable goal");
        Check(disconnected.CachedRoutes==1&&disconnected.CachedCells==0,"negative cache entry");
        Check(disconnected.Find(new Cell(1,1),new Cell(60,1))==null&&disconnected.CachedRoutes==1,"repeated unreachable goal");
        // Many distinct long routes must not exceed either memory cap.
        Array.Fill(split.Tiles,Terrain.Meadow);
        var bounded=new Pathfinder(split);
        for(int i=0;i<2200;i++)
        {
            var a=new Cell(i%World.Width,i/World.Width);
            var b=new Cell(World.Width-1-a.X,World.Height-1-a.Y);
            Check(bounded.Find(a,b)?.Count==a.Distance(b),"open-grid Manhattan path");
            Check(bounded.CachedRoutes<=Pathfinder.MaxCachedRoutes&&bounded.CachedCells<=Pathfinder.MaxCachedCells,"bounded route cache");
        }
        var shortRoutes=new Pathfinder(split);
        for(int i=0;i<2200;i++)
        {
            var a=new Cell(i%(World.Width-1),i/(World.Width-1));
            Check(shortRoutes.Find(a,new Cell(a.X+1,a.Y))?.Count==1,"short route");
        }
        Check(shortRoutes.CachedRoutes==Pathfinder.MaxCachedRoutes,"route-count cap evicts older entries");
        Console.WriteLine("Navigation checks completed (reference routes, cache isolation and bounds).");
    }
}
