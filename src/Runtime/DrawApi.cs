// UnderRailWorks: the drawing area of the API in Works' own types, so mods never hold the game's (a7m, cp9, a2f...).
// The handles are structs around the game's objects: the world pass runs these for every layer of every frame, and
// structs cost no allocations. Equality is the game object's identity; Key gives it as an object for identity tables
// (ConditionalWeakTable); IsNull replaces "== null". What each member does in the game: GameNames.cs (Layers,
// WorldViews, DrawContexts) and UnderRailWorks.md, "Drawing".
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using UnderRailWorks.Internal;

namespace UnderRailWorks
{

// The world view: the map's drawing for one frame.
public struct WorldView : IEquatable<WorldView>
{
    internal readonly a7m Game;
    internal WorldView(a7m view) { Game = view; }
    // True for an empty handle (no world view).
    public bool IsNull { get { return Game == null; } }
    // The game's view object, for identity tables (ConditionalWeakTable); null for an empty handle.
    public object Key { get { return Game; } }
    // The view's zoom as the game holds it (copied from the camera): the stored zoom, already divided by the
    // interface scale, not the zoom label's 1080p-equivalent percentage.
    public float Zoom { get { return WorldViews.Zoom(Game); } }
    // The view's clipping rasterizer state (shared by every view).
    public RasterizerState Clip { get { return WorldViews.Clip(Game); } }
    // Starts the world batch the way the world pass does (lighting shader included), with the states given: the
    // low-level way; BeginLikeWorld picks the world pass's own states.
    public void BeginWorldBatch(DrawContext context, SpriteSortMode sort, BlendState blend, SamplerState sampler, DepthStencilState depth, RasterizerState rasterizer)
    {
        WorldViews.BeginWorldBatch(Game, context.Game, sort, blend, sampler, depth, rasterizer);
    }
    // Starts the world batch exactly as the world pass begins it (a7m: deferred, alpha blending, point sampling, the
    // default depth test, scissor test on; the lighting shader and the view's transform included), with your own blend
    // or depth state where given (null: the world pass's). Draw layers into it with WorldDraw.LayerStep (or the
    // batch from DrawContext.Batch) and end it with DrawContext.EndBatch. Use it for anything that must cover exactly
    // the pixels the game's sprites did (a mask of what was drawn, a copy of it): a plain SpriteBatch places sprites up
    // to a game unit away from where the world batch put them (measured: Wall Vision's keyhole mask, Nov 2026). The
    // intent-level way; BeginWorldBatch takes every state.
    public void BeginLikeWorld(DrawContext context, BlendState blend = null, DepthStencilState depth = null)
    {
        WorldViews.BeginWorldBatch(Game, context.Game, SpriteSortMode.Deferred, blend ?? BlendState.AlphaBlend, SamplerState.PointClamp, depth ?? DepthStencilState.Default, WorldViews.PassRasterizer);
    }
    // Layers with their own shader, drawn after the world (key: the shader's name, e.g. "Outline"): a new copy each
    // call; empty when the view has none.
    public IDictionary<string, IList<Layer>> ShaderLayers
    {
        get
        {
            var all = WorldViews.ShaderLayers(Game);
            var result = new Dictionary<string, IList<Layer>>();
            if (all != null) foreach (var kv in all) { var list = new List<Layer>(kv.Value.Count); foreach (var l in kv.Value) list.Add(new Layer(l)); result[kv.Key] = list; }
            return result;
        }
    }
    public bool Equals(WorldView o) { return ReferenceEquals(Game, o.Game); }
    public override bool Equals(object o) { return o is WorldView && Equals((WorldView)o); }
    public override int GetHashCode() { return RuntimeHelpers.GetHashCode(Game); }
    public static bool operator ==(WorldView a, WorldView b) { return ReferenceEquals(a.Game, b.Game); }
    public static bool operator !=(WorldView a, WorldView b) { return !ReferenceEquals(a.Game, b.Game); }
}

// The game's draw context for the frame.
public struct DrawContext : IEquatable<DrawContext>
{
    internal readonly cp9 Game;
    internal DrawContext(cp9 context) { Game = context; }
    // True for an empty handle (no draw context).
    public bool IsNull { get { return Game == null; } }
    // The graphics device it draws on.
    public GraphicsDevice Device { get { return DrawContexts.Device(Game); } }
    // Ends whichever batch is active.
    public void EndBatch() { DrawContexts.EndBatch(Game); }
    // Begins the plain batch again with this rasterizer state (as the shader pass ends).
    public void ResumeBatch(RasterizerState rasterizer) { DrawContexts.ResumeBatch(Game, rasterizer); }
    // The batch the context draws with now (the world's while one is set).
    public GameBatch Batch { get { return new GameBatch(Game.b()); } }
    public bool Equals(DrawContext o) { return ReferenceEquals(Game, o.Game); }
    public override bool Equals(object o) { return o is DrawContext && Equals((DrawContext)o); }
    public override int GetHashCode() { return RuntimeHelpers.GetHashCode(Game); }
    public static bool operator ==(DrawContext a, DrawContext b) { return ReferenceEquals(a.Game, b.Game); }
    public static bool operator !=(DrawContext a, DrawContext b) { return !ReferenceEquals(a.Game, b.Game); }
}

// One of the game's sprite batches.
public struct GameBatch
{
    internal readonly ob Game;
    internal GameBatch(ob batch) { Game = batch; }
    // True for an empty handle (no batch).
    public bool IsNull { get { return Game == null; } }
    // Ends the batch.
    public void End() { Game.an(); }
    // Begins the batch with these states and effect.
    public void Begin(SpriteSortMode sort, BlendState blend, SamplerState sampler, DepthStencilState depth, RasterizerState rasterizer, Effect effect)
    {
        DrawContexts.Begin(Game, sort, blend, sampler, depth, rasterizer, effect);
    }
}

// A layer shader of the game, e.g. "Outline".
public struct LayerShader
{
    internal readonly cmk Game;
    internal LayerShader(cmk shader) { Game = shader; }
    // True for an empty handle: Find found no shader of that name.
    public bool IsNull { get { return Game == null; } }
    // The game's layer shader of that name, e.g. "Outline"; IsNull when there is none or the name is empty.
    public static LayerShader Find(string name) { return new LayerShader(b6l.a(name)); }
    // Its effect for this context and view, as the shader pass uses it.
    public Effect Effect(DrawContext context, WorldView view) { return DrawContexts.ShaderEffect(Game, context.Game, view.Game); }
    // Sets the effect's parameters for one layer, as the shader pass does before drawing it.
    public void SetParameters(Effect effect, Layer layer, WorldView view) { DrawContexts.ShaderParameters(Game, effect, layer.Game, view.Game); }
}

// What a world layer is: floor, scenery, a character's body, a shadow, a marker, a shield or an outline.
public enum LayerKind { Other = 0, Floor = 1, Scenery = 2, Body = 3, Shadow = 4, Marker = 5, Shield = 6, Outline = 7 }

// One sprite layer of the world pass: a creature's body, a wall piece, a floor tile, a shadow...
public struct Layer : IEquatable<Layer>
{
    internal readonly a2f Game;
    internal Layer(a2f layer) { Game = layer; }
    // True for an empty handle (no layer).
    public bool IsNull { get { return Game == null; } }
    // The game's layer object, for identity tables (ConditionalWeakTable); null for an empty handle.
    public object Key { get { return Game; } }
    // Where it is drawn (layout units; Interface.ToPixels gives screen pixels).
    public Rectangle Bounds { get { return Layers.Bounds(Game); } }
    // Its part of the texture (texture pixels).
    public Rectangle Source { get { return Layers.Source(Game); } }
    // Its tint (null: none).
    public Color? Tint { get { return Layers.Tint(Game); } }
    // Changes its tint (null: none). The layer is the game's own object, so the game draws it with the new tint.
    public void SetTint(Color? tint) { Layers.SetTint(Game, tint); }
    // Its rotation as drawn (passed to the sprite draw).
    public float Rotation { get { return Layers.Rotation(Game); } }
    // Its horizontal / vertical flip as drawn.
    public SpriteEffects Flip { get { return Layers.Flip(Game); } }
    // Its id: "SHD" a shadow, "marker", "shield"..., or null for a body or a piece of scenery.
    public string Id { get { return Layers.Id(Game); } }
    // The layers of its entity this frame (IsNull when it has no owner).
    public LayerSet Owner { get { return new LayerSet(Layers.Owner(Game)); } }
    // The entity it belongs to (IsNull when it has no owner).
    public MapObject Entity { get { return new MapObject(Layers.Entity(Game)); } }
    // It has a sprite and is shown: only these are drawn.
    public bool Drawable { get { return Game.d != null && (bool)Layers.ShownField.GetValue(Game); } }
    // The name of the shader it is drawn with after the world (e.g. "Outline"); null for ordinary layers.
    public string ShaderName { get { return Game.u; } }
    // One of that shader's values for this layer (e.g. "OutlineColor"); null when it has none of that name.
    public object ShaderParameter(string name) { object v; return Game.v != null && Game.v.TryGetValue(name, out v) ? v : null; }
    // Floor or ground: flat on the floor.
    public bool IsFlat { get { return Layers.IsFlat(Game); } }
    // Its sprite with another colour (e.g. white for a silhouette).
    public void Draw(DrawContext context, Color color) { Layers.Draw(Game, context.Game, color); }
    // Drawn the game's way, e.g. from a DrawLayer handler that draws it somewhere else.
    public void DrawAsGame(DrawContext context, LayerView view) { Game.f3(context.Game, view.Game); }
    // The same in the shader pass, where the world view itself is the view.
    public void DrawAsGame(DrawContext context, WorldView view) { Game.f3(context.Game, view.Game); }
    // What it is: Floor (floor and ground, flat), Scenery (walls, props, doors: standing), Body (a character's own
    // sprite), Shadow, Marker (selection marks under characters), Shield, Outline (any layer with its own shader, drawn
    // in the shader pass, step 4); Other for an empty handle, or a layer with no entity, shader or such id.
    public LayerKind Kind
    {
        get
        {
            if (Game == null) return LayerKind.Other;
            if (Game.u != null) return LayerKind.Outline;
            var id = Id;
            if (id == "SHD") return LayerKind.Shadow;
            if (id == "marker") return LayerKind.Marker;
            if (id == "shield") return LayerKind.Shield;
            if (IsFlat) return LayerKind.Floor;
            var e = Layers.Entity(Game);
            if (e == null) return LayerKind.Other;
            return Entities.Character(e) != null ? LayerKind.Body : LayerKind.Scenery;
        }
    }
    // Standing scenery that is in front of the character: on its square or nearer the camera on both map axes (Wall
    // Vision's rule). Draw order can't tell: a walking character is drawn after the wall piece on the square
    // it's leaving, and floor beside it is drawn after it. False for any layer that isn't Scenery, or a null character.
    public bool IsInFrontOf(Character character)
    {
        if (character == null || Kind != LayerKind.Scenery) return false;
        var own = Entities.MapPosition(Layers.Entity(Game));
        var at = character.Position;
        return own.X > (float)Math.Floor(at.X) - 0.01f && own.Y > (float)Math.Floor(at.Y) - 0.01f;
    }
    // In front of the character (IsInFrontOf) and its rectangle meets where the character was drawn last frame
    // (Character.ScreenBounds): this layer hides part of it. False when the character wasn't drawn last frame.
    public bool Covers(Character character)
    {
        if (!IsInFrontOf(character)) return false;
        var b = character.ScreenBounds;
        return b != null && Bounds.Intersects(b.Value);
    }
    // Whether its sprite shows at a point (layout units, as Bounds), not just inside its rectangle: the texture's
    // pixels, else the game's sprite mask (8-pixel cells, as mouse picking uses them), else solid in the whole
    // rectangle; for a character, its body and its overlays. False outside the rectangle or without a sprite.
    public bool IsSolidAt(Point at) { return SpriteMasks.Solid(Game, at.X, at.Y); }
    // How much of the two sprites lie over each other: points solid in both, sampled every `step` layout units where
    // their rectangles meet (0: their visible parts don't touch, e.g. a railing beside a character, not over it).
    public int SolidOverlap(Layer other, int step = 2) { return SpriteMasks.Overlap(Game, other.Game, step); }
    // A plain sprite, not a character's composite (which rebuilds its cached picture when drawn).
    public bool IsPlainSprite { get { return Game.d is e4m; } }
    // The sprite source's kind, for logs.
    public string SpriteKind { get { return Game.d == null ? "-" : Game.d.GetType().Name; } }
    public bool Equals(Layer o) { return ReferenceEquals(Game, o.Game); }
    public override bool Equals(object o) { return o is Layer && Equals((Layer)o); }
    public override int GetHashCode() { return RuntimeHelpers.GetHashCode(Game); }
    public static bool operator ==(Layer a, Layer b) { return ReferenceEquals(a.Game, b.Game); }
    public static bool operator !=(Layer a, Layer b) { return !ReferenceEquals(a.Game, b.Game); }
}

// An entity's layers for one frame (new every frame).
public struct LayerSet : IEquatable<LayerSet>
{
    internal readonly bym Game;
    internal LayerSet(bym set) { Game = set; }
    // True for an empty handle (no layer set).
    public bool IsNull { get { return Game == null; } }
    // The game's set object (new every frame), for identity tables; null for an empty handle.
    public object Key { get { return Game; } }
    // The entity these layers belong to (IsNull for an empty handle).
    public MapObject Entity { get { return new MapObject(Game == null ? null : Game.b); } }
    // Tab would outline this entity this frame.
    public bool HasOutline { get { return Outlines.Has(Game); } }
    public bool Equals(LayerSet o) { return ReferenceEquals(Game, o.Game); }
    public override bool Equals(object o) { return o is LayerSet && Equals((LayerSet)o); }
    public override int GetHashCode() { return RuntimeHelpers.GetHashCode(Game); }
    public static bool operator ==(LayerSet a, LayerSet b) { return ReferenceEquals(a.Game, b.Game); }
    public static bool operator !=(LayerSet a, LayerSet b) { return !ReferenceEquals(a.Game, b.Game); }
}

// Something on the map: a wall piece, a prop, a creature, a floor tile.
public struct MapObject : IEquatable<MapObject>
{
    internal readonly b0b Game;
    internal MapObject(b0b e) { Game = e; }
    // True for an empty handle (no map object).
    public bool IsNull { get { return Game == null; } }
    // The game's object, for identity tables (ConditionalWeakTable); null for an empty handle.
    public object Key { get { return Game; } }
    // Its map position: X and Y in squares (larger = nearer the camera), Z height.
    public Vector3 MapPosition { get { return Entities.MapPosition(Game); } }
    // A floor or ground tile: flat on the floor.
    public bool IsFlat { get { return Entities.IsFloor(Game) || Entities.IsGround(Game); } }
    // The character it is (null for walls, props, floors).
    public Character Character { get { return Entities.Character(Game) == null ? null : UnderRailWorks.Character.Of(Game); } }
    public bool Equals(MapObject o) { return ReferenceEquals(Game, o.Game); }
    public override bool Equals(object o) { return o is MapObject && Equals((MapObject)o); }
    public override int GetHashCode() { return RuntimeHelpers.GetHashCode(Game); }
    public static bool operator ==(MapObject a, MapObject b) { return ReferenceEquals(a.Game, b.Game); }
    public static bool operator !=(MapObject a, MapObject b) { return !ReferenceEquals(a.Game, b.Game); }
}

// A map tile, as the world pass hands it to the tile-extras step.
public struct MapTile
{
    internal readonly ak1 Game;
    internal MapTile(ak1 tile) { Game = tile; }
    // True for an empty handle (no tile).
    public bool IsNull { get { return Game == null; } }
    // Its tile coordinates (as TileMarks and World.HoveredTile); 0,0 for an empty handle.
    public Point Location { get { return Game == null ? Point.Zero : Game.Location; } }
}

// The view a layer is drawn for, passed through to DrawAsGame.
public struct LayerView { internal readonly bkx Game; internal LayerView(bkx view) { Game = view; } }
}
