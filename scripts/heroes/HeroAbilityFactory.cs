using Godot;
using System;
using System.Collections.Generic;
using AetherSurge.UI;
using AetherSurge.Heroes.Abilities;

namespace AetherSurge.Heroes;

public static class HeroAbilityFactory
{
    static readonly Dictionary<string, Func<Node>> Factories = new(StringComparer.OrdinalIgnoreCase)
    {
        ["raging_cleave"] = () => new RagingCleaveAbility { Name = "RagingCleave" },
        ["stone_skin"] = () => new StoneSkinAbility { Name = "StoneSkin" },
        ["ground_slam"] = () => new GroundSlamAbility { Name = "GroundSlam" },
        ["berserkers_fury"] = () => new BerserkersFuryAbility { Name = "BerserkersFury" },
        ["frost_arrows"] = () => new FrostArrowsAbility { Name = "FrostArrows" },
        ["gust"] = () => new GustAbility { Name = "Gust" },
        ["multishot"] = () => new MultishotAbility { Name = "Multishot" },
        ["marksmanship"] = () => new MarksmanshipAbility { Name = "Marksmanship" },
        ["necromastery"] = () => new NecromasteryPassive { Name = "Necromastery" },
        ["presence_of_the_dark_lord"] = () => new PresenceOfTheDarkLordPassive { Name = "PresenceOfTheDarkLord" },
        ["shadowraze_near"] = CreateShadowrazeNear,
        ["shadowraze_mid"] = CreateShadowrazeMid,
        ["shadowraze_far"] = CreateShadowrazeFar,
        ["requiem_of_souls"] = () => new RequiemOfSoulsAbility { Name = "RequiemOfSouls" },
        ["meat_hook"] = () => new MeatHookAbility { Name = "MeatHook" },
        ["rot"] = () => new RotAbility { Name = "Rot" },
        ["flesh_heap"] = () => new FleshHeapPassive { Name = "FleshHeap" },
        ["dismember"] = () => new DismemberAbility { Name = "Dismember" },
        ["fireball"] = () => new FireballAbility { Name = "Fireball" },
        ["heal"] = () => new HealAbility { Name = "InnerVitality" },
        ["stun"] = () => new StunAbility { Name = "StormBolt" },
        ["ultimate"] = () => new UltimateAbility { Name = "AetherSurge" }
    };

    public static void AttachAbilities(Node abilitiesRoot, HeroDefinition definition)
    {
        foreach (string abilityId in definition.AbilityIds)
        {
            if (string.IsNullOrWhiteSpace(abilityId))
                continue;

            Node? abilityNode = Create(abilityId);
            if (abilityNode == null)
            {
                GD.PushWarning($"Hero '{definition.HeroId}' references unknown ability id '{abilityId}'.");
                continue;
            }

            abilitiesRoot.AddChild(abilityNode);
        }
    }

    public static Node? Create(string abilityId)
    {
        if (!Factories.TryGetValue(abilityId, out var factory))
            return null;

        return factory();
    }

    static Node CreateShadowrazeNear()
    {
        return new ShadowrazeAbility
        {
            Name = "ShadowrazeNear",
            AbilityName = "Shadowraze Near",
            Description = "Detonates hellfire in front of the hero at close range.",
            DistanceFromCaster = 7.25f,
            ManaCost = 75f,
            Cooldown = 10f,
            Color = new Color(1f, 0.42f, 0.14f, 1f),
            Icon = HudIconFactory.CreateAbilityIcon("raze_near")
        };
    }

    static Node CreateShadowrazeMid()
    {
        return new ShadowrazeAbility
        {
            Name = "ShadowrazeMid",
            AbilityName = "Shadowraze Mid",
            Description = "Detonates hellfire in front of the hero at medium range.",
            DistanceFromCaster = 12.0f,
            ManaCost = 75f,
            Cooldown = 10f,
            Color = new Color(1f, 0.56f, 0.18f, 1f),
            Icon = HudIconFactory.CreateAbilityIcon("raze_mid")
        };
    }

    static Node CreateShadowrazeFar()
    {
        return new ShadowrazeAbility
        {
            Name = "ShadowrazeFar",
            AbilityName = "Shadowraze Far",
            Description = "Detonates hellfire in front of the hero at long range.",
            DistanceFromCaster = 16.75f,
            ManaCost = 75f,
            Cooldown = 10f,
            Color = new Color(1f, 0.68f, 0.22f, 1f),
            Icon = HudIconFactory.CreateAbilityIcon("raze_far")
        };
    }
}
