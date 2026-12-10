namespace WillowValley.Core;

// Save version 3 remains additive. Missing legacy fields retain their initialized
// defaults; explicitly null containers and impossible enum values are corruption.
public sealed partial class World
{
    public const int MaxSaveBytes=64*1024*1024;
    private static bool InRange(double value,double low,double high)=>double.IsFinite(value)&&value>=low&&value<=high;
    private void ValidateSaveShape()
    {
        if(Version!=SaveVersion||Tiles==null||Tiles.Length!=Width*Height||Deposits==null||Deposits.Length!=Width*Height||
            Villages==null||Villages.Count!=3||People==null||People.Count>PopulationLimit||RandomState==0||Tick<0||NextId<1||
            Relations==null||Relations.Length!=3||Relations.Any(n=>n<0||n>100)||Era<0||Era>2)
            throw new InvalidDataException("Invalid or unsupported world header");
        if(Tiles.Any(t=>!Enum.IsDefined(t))||Deposits.Any(n=>n<0)||TrailWear==null||TrailWear.Length!=Footpaths.Size)
            throw new InvalidDataException("Invalid terrain data");
        if(Events==null||Events.Count>120||Events.Any(e=>e==null||e.Text==null||e.Kind==null||e.Day<1||e.Day>Day)||
            History==null||History.Count>365||History.Any(h=>h==null||h.Day<1||h.Day>Day||h.Population<0||h.Births<0||h.Buildings<0||h.Trades<0)||
            Conversations==null||Conversations.Count>SocialLife.HistoryLimit||Conversations.Any(c=>c==null||c.Speaker==null||c.Listener==null))
            throw new InvalidDataException("Invalid world history");
        for(int i=0;i<Villages.Count;i++)
        {
            var v=Villages[i];
            if(v==null||v.Id!=i||string.IsNullOrWhiteSpace(v.Name)||!Walkable(v.Center)||v.Stock==null||v.Stock.Length!=4||
                v.Stock.Any(n=>!double.IsFinite(n)||n<0)||v.Buildings==null||v.Buildings.Count>Width*Height||
                v.Buildings.Any(b=>b==null||!Enum.IsDefined(b.Kind)||!Walkable(b.Cell)||b.BuiltDay<1||b.BuiltDay>Day))
                throw new InvalidDataException("Invalid village data");
            if(v.Construction is { } site&&(!Enum.IsDefined(site.Kind)||!Walkable(site.Cell)))
                throw new InvalidDataException("Invalid construction data");
        }
        foreach(var p in People)
        {
            if(p==null||string.IsNullOrWhiteSpace(p.Name)||p.Trait==null||p.DecisionReason==null||p.Path==null||p.Path.Count>Width*Height||
                p.Parents==null||p.Parents.Count>2||p.Friends==null||p.Friends.Any(f=>f.Key<=0||f.Key>=NextId||f.Key==p.Id||f.Value<0||f.Value>100)||
                p.Memories==null||p.Memories.Count>18||p.Memories.Any(m=>m==null||m.Text==null||m.Day<1||m.Day>Day))
                throw new InvalidDataException("Invalid resident data");
        }
        if(Animals==null||Animals.Count>AnimalLimit||Animals.Any(a=>a==null)||Pasture==null||FishStocks==null||
            Pasture.Length!=Width*Height||FishStocks.Length!=Width*Height)
            throw new InvalidDataException("Invalid ecology containers");
    }
}
