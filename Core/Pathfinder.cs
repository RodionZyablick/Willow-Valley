namespace WillowValley.Core;

/// <summary>Deterministic grid A*. The walkability map is immutable after generation.
/// Reuses search buffers; the LRU is bounded by both routes and stored cells.
/// Cached arrays are never exposed to agents, which may clear their own paths.</summary>
public sealed class Pathfinder
{
    private const int Size=World.Width*World.Height;
    internal const int MaxCachedRoutes=2048, MaxCachedCells=100_000;
    private readonly World world;
    private readonly int[] costs=new int[Size], parents=new int[Size], seen=new int[Size];
    private readonly PriorityQueue<(int Index,int Cost),(int Priority,int Sequence)> open=new();
    private sealed record CacheEntry((Cell Start,Cell Goal) Key,Cell[]? Path);
    private readonly Dictionary<(Cell Start,Cell Goal),LinkedListNode<CacheEntry>> cache=new();
    private readonly LinkedList<CacheEntry> recent=new();
    private int stamp, cachedCells;
    internal int CachedRoutes=>cache.Count;
    internal int CachedCells=>cachedCells;
    private static readonly Cell[] Directions={new(1,0),new(0,1),new(-1,0),new(0,-1)};
    public Pathfinder(World world)=>this.world=world;
    private static Cell At(int index)=>new(index%World.Width,index/World.Width);
    private List<Cell>? Store((Cell Start,Cell Goal) key,Cell[]? path)
    {
        int length=path?.Length??0;
        if(length<=MaxCachedCells)
        {
            while(cache.Count>=MaxCachedRoutes||cachedCells+length>MaxCachedCells)
            {
                var oldest=recent.Last!;
                cachedCells-=oldest.Value.Path?.Length??0;
                cache.Remove(oldest.Value.Key);recent.RemoveLast();
            }
            var node=recent.AddFirst(new CacheEntry(key,path));cache.Add(key,node);cachedCells+=length;
        }
        return path==null?null:new List<Cell>(path);
    }
    public List<Cell>? Find(Cell start,Cell goal)
    {
        if(!world.Walkable(start)||!world.Walkable(goal))return null;
        if(start==goal)return new();
        var key=(start,goal);
        if(cache.TryGetValue(key,out var known))
        {
            recent.Remove(known);recent.AddFirst(known);
            return known.Value.Path is { } path?new List<Cell>(path):null;
        }
        if(stamp==int.MaxValue){Array.Clear(seen,0,seen.Length);stamp=0;}
        stamp++;
        open.Clear();
        int first=world.Index(start),last=world.Index(goal),sequence=0;
        seen[first]=stamp;costs[first]=0;parents[first]=-1;
        open.Enqueue((first,0),(start.Distance(goal),sequence++));
        while(open.TryDequeue(out var current,out _))
        {
            if(costs[current.Index]!=current.Cost)continue;
            if(current.Index==last)
            {
                // A unit-cost path has exactly costs[last] cells, excluding start.
                var route=new Cell[current.Cost];int index=last;
                for(int i=route.Length-1;i>=0;i--){route[i]=At(index);index=parents[index];}
                return Store(key,route);
            }
            var cell=At(current.Index);
            foreach(var direction in Directions)
            {
                var next=new Cell(cell.X+direction.X,cell.Y+direction.Y);
                if(!world.Walkable(next))continue;
                int n=world.Index(next),cost=current.Cost+1;
                if(seen[n]==stamp&&costs[n]<=cost)continue;
                seen[n]=stamp;costs[n]=cost;parents[n]=current.Index;
                open.Enqueue((n,cost),(cost+next.Distance(goal),sequence++));
            }
        }
        // Disconnected regions can be queried repeatedly; remember failure too.
        return Store(key,null);
    }
}
