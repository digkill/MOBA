using Godot;
using AetherSurge.Heroes;

namespace AetherSurge.UI;

/// <summary>
/// Shared 3D portrait setup used by HUD, hero select, and the portrait editor.
/// </summary>
public static class HeroPortraitRig
{
    public static Node3D? SpawnModel(HeroDefinition hero, Node3D parent, HeroDefinition.HeroPortraitSettings? portraitOverride = null)
    {
        if (string.IsNullOrWhiteSpace(hero.ModelPath) || !ResourceLoader.Exists(hero.ModelPath))
            return null;

        var scene = GD.Load<PackedScene>(hero.ModelPath);
        if (scene == null)
            return null;

        var modelRoot = scene.Instantiate<Node3D>();
        modelRoot.Name = "PortraitModel";
        parent.AddChild(modelRoot);
        ApplyTransform(modelRoot, hero, portraitOverride);
        PlayAnimation(modelRoot, hero.IdleAnimations);
        return modelRoot;
    }

    public static void ApplyTransform(Node3D modelRoot, HeroDefinition hero, HeroDefinition.HeroPortraitSettings? portraitOverride = null)
    {
        var portrait = portraitOverride ?? hero.PortraitSettings;
        float scaleMultiplier = portrait.ModelScaleMultiplier > 0f ? portrait.ModelScaleMultiplier : 0.92f;
        modelRoot.Scale = Vector3.One * (hero.ModelScale * scaleMultiplier);
        modelRoot.Position = hero.ModelOffset + portrait.ModelOffset - new Vector3(0f, hero.CollisionHeight * 0.52f, 0f);
        modelRoot.RotationDegrees = hero.ModelRotationDegrees + portrait.ModelRotationDegrees;
    }

    public static void FitCamera(Camera3D camera, HeroDefinition hero, Node3D modelRoot, HeroDefinition.HeroPortraitSettings? portraitOverride = null)
    {
        var portraitSettings = portraitOverride ?? hero.PortraitSettings;
        bool hasCustomCamera = portraitSettings.CameraFov > 0f ||
            portraitSettings.CameraOffset != Vector3.Zero ||
            portraitSettings.LookAtOffset != Vector3.Zero;

        if (hasCustomCamera)
        {
            camera.Fov = portraitSettings.CameraFov > 0f ? portraitSettings.CameraFov : 14f;
            camera.Position = portraitSettings.CameraOffset;
            camera.LookAt(portraitSettings.LookAtOffset, Vector3.Up);
            return;
        }

        float targetHeight = Mathf.Max(1.2f, hero.CollisionHeight);
        if (TryGetBounds(modelRoot, out var bounds))
        {
            targetHeight = Mathf.Max(targetHeight, bounds.Size.Y);
            Vector3 center = bounds.GetCenter();
            Vector3 portraitFocus = new(center.X, bounds.Position.Y + targetHeight * 0.78f, center.Z);
            camera.Fov = 14f;
            camera.Position = portraitFocus + new Vector3(0f, 0f, targetHeight * 0.78f);
            camera.LookAt(portraitFocus, Vector3.Up);
            return;
        }

        camera.Fov = 14f;
        camera.Position = new Vector3(0f, targetHeight * 0.82f, targetHeight * 0.78f);
        camera.LookAt(new Vector3(0f, targetHeight * 0.82f, 0f), Vector3.Up);
    }

    public static void PlayAnimation(Node root, string[] preferredAnimations)
    {
        var player = FindAnimationPlayer(root);
        if (player == null)
            return;

        string[] animations = player.GetAnimationList();
        if (animations.Length == 0)
            return;

        string selected = animations[0];
        foreach (string preferred in preferredAnimations)
        {
            foreach (string candidate in animations)
            {
                if (candidate == preferred || candidate.EndsWith("/" + preferred) || candidate.Contains(preferred))
                {
                    selected = candidate;
                    goto PlayAnimation;
                }
            }
        }

        foreach (string candidate in animations)
        {
            if (candidate.ToLowerInvariant().Contains("idle"))
            {
                selected = candidate;
                break;
            }
        }

    PlayAnimation:
        var animation = player.GetAnimation(selected);
        if (animation != null)
            animation.LoopMode = Animation.LoopModeEnum.Linear;
        player.Play(selected);
        player.Advance(0);
    }

    public static AnimationPlayer? FindAnimationPlayer(Node root)
    {
        if (root is AnimationPlayer player)
            return player;

        foreach (Node child in root.GetChildren())
        {
            var found = FindAnimationPlayer(child);
            if (found != null)
                return found;
        }

        return null;
    }

    public static bool TryGetBounds(Node root, out Aabb bounds)
    {
        bool hasBounds = false;
        bounds = default;
        CollectBounds(root, Transform3D.Identity, ref hasBounds, ref bounds);
        return hasBounds;
    }

    static void CollectBounds(Node node, Transform3D parentTransform, ref bool hasBounds, ref Aabb bounds)
    {
        Transform3D currentTransform = parentTransform;
        if (node is Node3D node3D)
            currentTransform = currentTransform * node3D.Transform;

        if (node is MeshInstance3D meshInstance && meshInstance.Mesh != null)
        {
            Aabb localAabb = meshInstance.Mesh.GetAabb();
            Vector3[] corners =
            {
                localAabb.Position,
                localAabb.Position + new Vector3(localAabb.Size.X, 0f, 0f),
                localAabb.Position + new Vector3(0f, localAabb.Size.Y, 0f),
                localAabb.Position + new Vector3(0f, 0f, localAabb.Size.Z),
                localAabb.Position + new Vector3(localAabb.Size.X, localAabb.Size.Y, 0f),
                localAabb.Position + new Vector3(localAabb.Size.X, 0f, localAabb.Size.Z),
                localAabb.Position + new Vector3(0f, localAabb.Size.Y, localAabb.Size.Z),
                localAabb.End
            };

            foreach (Vector3 corner in corners)
            {
                Vector3 worldCorner = currentTransform * corner;
                if (!hasBounds)
                {
                    bounds = new Aabb(worldCorner, Vector3.Zero);
                    hasBounds = true;
                }
                else
                {
                    bounds = bounds.Expand(worldCorner);
                }
            }
        }

        foreach (Node child in node.GetChildren())
            CollectBounds(child, currentTransform, ref hasBounds, ref bounds);
    }
}
