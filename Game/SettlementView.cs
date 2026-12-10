using Godot;
using WillowValley.Core;
namespace WillowValley.Game;

/// <summary>Draw cached canvas commands from measured foot traffic, with a limited palette and round junctions.
/// Redrawn only when a wear threshold is crossed or the season changes, never for each footstep.</summary>
public partial class SettlementView : Node2D
{
    public World WorldModel {get;set;}=null!;
    public override void _Draw()
    {
        if(WorldModel==null)return;
        int season=WorldModel.Season;
        string[] outer={"#8d9064","#96905f","#988263","#bac7c2"};
        string[] inner={"#b0ad77","#c3ae7e","#c5a87b","#d5d9cb"};
        var border=new Color(outer[season]);var dirt=new Color(inner[season]);
        var levels=new List<(Cell A,Cell B,int Level)>();
        var nodes=new Dictionary<Cell,int>();
        for(int i=0;i<WorldModel.TrailWear.Length;i++)
        {
            int level=Footpaths.Level(WorldModel.TrailWear[i]);if(level==0)continue;
            var (a,b)=Footpaths.Edge(i);levels.Add((a,b,level));
            nodes[a]=Math.Max(nodes.GetValueOrDefault(a),level);nodes[b]=Math.Max(nodes.GetValueOrDefault(b),level);
        }
        // Draw outlines for all widths before the interiors, so intersections remain continuous.
        for(int pass=0;pass<2;pass++)
        {
            foreach(var edge in levels)
            {
                float width=Width(edge.Level)+(pass==0?4:0);
                DrawLine(TerrainView.Center(edge.A),TerrainView.Center(edge.B),pass==0?border:dirt,width);
            }
            foreach(var (cell,level) in nodes)DrawCircle(TerrainView.Center(cell),(Width(level)+(pass==0?4:0))*.5f,pass==0?border:dirt);
        }
    }
    private static float Width(int level)=>level switch {1=>3f,2=>6f,_=>10f};
}
