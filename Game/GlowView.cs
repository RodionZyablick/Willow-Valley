using Godot;
using WillowValley.Core;
namespace WillowValley.Game;

/// <summary>Shared additive gradient, culled to camera.</summary>
public partial class GlowView : Node2D
{
    public World WorldModel {get;set;}=null!;
    public Camera2D Camera {get;set;}=null!;
    public float Strength {get;set;}
    public float Clock {get;set;}
    private Texture2D glow=null!;
    private VillageDetail[] lamps=Array.Empty<VillageDetail>();
    public void SetDetails(IEnumerable<VillageDetail> details)=>lamps=details.Where(d=>d.Kind==DetailKind.Lantern).ToArray();
    private static readonly float[] WindowOffsets={-9f,10f};
    public override void _Ready()
    {
        glow=GD.Load<Texture2D>("res://assets/art/glow.png");TextureFilter=TextureFilterEnum.Linear;
        Material=new CanvasItemMaterial{BlendMode=CanvasItemMaterial.BlendModeEnum.Add,LightMode=CanvasItemMaterial.LightModeEnum.Unshaded};
    }
    public override void _Draw()
    {
        if(WorldModel==null||Camera==null||glow==null||Strength<.07f)return;
        var size=GetViewportRect().Size/Camera.Zoom;var view=new Rect2(Camera.GetScreenCenterPosition()-size*.5f,size).Grow(75);
        foreach(var v in WorldModel.Villages)foreach(var b in v.Buildings)
        {
            if(b.Kind is not (BuildingKind.House or BuildingKind.Hall or BuildingKind.Workshop))continue;
            var at=TerrainView.Center(b.Cell);if(!view.HasPoint(at))continue;
            float phase=TerrainView.Hash(b.Cell.X,b.Cell.Y,WorldModel.Seed)%100;float a=Strength*(.82f+.10f*Mathf.Sin(Clock*.8f+phase));
            DrawTextureRect(glow,new Rect2(at-new Vector2(43,40),new Vector2(86,68)),false,new Color(1,.59f,.27f,a*.27f));
            foreach(float x in WindowOffsets)
            {
                var p=at+new Vector2(x,-17);DrawTextureRect(glow,new Rect2(p-new Vector2(14,14),new Vector2(28,28)),false,new Color(1,.68f,.28f,a*.72f));
            }
        }
        foreach(var lamp in lamps)
        {
            var foot=TerrainView.Center(lamp.Cell)+new Vector2(lamp.OffsetX,lamp.OffsetY);
            if(!view.HasPoint(foot))continue;
            var light=foot+new Vector2(0,-20);
            DrawTextureRect(glow,new Rect2(light-new Vector2(22,22),new Vector2(44,44)),false,new Color(1,.68f,.30f,Strength*.55f));
            DrawTextureRect(glow,new Rect2(foot-new Vector2(30,22),new Vector2(60,44)),false,new Color(1,.57f,.27f,Strength*.15f));
        }
    }
}
