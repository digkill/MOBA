using Godot;
using System.Collections.Generic;
using AetherSurge.Core;
using AetherSurge.Heroes;

namespace AetherSurge.UI;

/// <summary>
/// Item shop with categories, item tooltips, and purchase system.
/// </summary>
public partial class ShopUI : PanelContainer
{
    HeroController? _hero;
    Label? _goldLabel;
    GridContainer? _itemGrid;
    Label? _tooltipLabel;
    bool _isOpen;

    static readonly InventoryItem[] Items =
    {
        new("healing_salve", "Healing Salve", "SALVE", 110, RestoreHealth: 400, Description: "Active: restores 400 HP and is consumed.", ConsumeOnUse: true, Icon: HudIconFactory.CreateItemIcon("healing_salve")),
        new("clarity", "Clarity", "MANA", 50, RestoreMana: 190, Description: "Active: restores 190 Mana and is consumed.", ConsumeOnUse: true, Icon: HudIconFactory.CreateItemIcon("clarity")),
        new("tp_scroll", "TP Scroll", "TP", 100, Description: "Active: teleports the hero to fountain and is consumed.", PreferredSlot: ItemSlot.TPSlot, ConsumeOnUse: true, TeleportToFountain: true, Icon: HudIconFactory.CreateItemIcon("tp_scroll")),
        new("neutral_charm", "Neutral Charm", "RELIC", 650, RestoreHealth: 140, RestoreMana: 140, Description: "Neutral slot active: restores health and mana on cooldown.", PreferredSlot: ItemSlot.NeutralSlot, Cooldown: 20f, Icon: HudIconFactory.CreateItemIcon("neutral_charm")),
        new("iron_branch", "Iron Branch", "BRANCH", 50, 1, 1, 1, Description: "+1 All Stats", Icon: HudIconFactory.CreateItemIcon("iron_branch")),
        new("gauntlets", "Gauntlets of Strength", "GAUNT", 145, StrengthBonus: 3, Description: "+3 Strength", Icon: HudIconFactory.CreateItemIcon("gauntlets")),
        new("slippers", "Slippers of Agility", "SLIP", 145, AgilityBonus: 3, Description: "+3 Agility", Icon: HudIconFactory.CreateItemIcon("slippers")),
        new("mantle", "Mantle of Intelligence", "MANT", 145, IntelligenceBonus: 3, Description: "+3 Intelligence", Icon: HudIconFactory.CreateItemIcon("mantle")),
        new("boots", "Boots of Speed", "BOOTS", 500, MoveSpeedBonus: 50, Description: "Passive: +50 move speed. Active: haste burst on cooldown.", Cooldown: 14f, ActiveMoveSpeedBonus: 100f, ActiveMoveSpeedDuration: 4f, Icon: HudIconFactory.CreateItemIcon("boots")),
        new("broadsword", "Broadsword", "SWORD", 1000, DamageBonus: 15, Description: "+15 Damage", Icon: HudIconFactory.CreateItemIcon("broadsword")),
        new("chainmail", "Chainmail", "MAIL", 550, ArmorBonus: 5, Description: "+5 Armor", Icon: HudIconFactory.CreateItemIcon("chainmail")),
        new("staff", "Staff of Wizardry", "STAFF", 1000, IntelligenceBonus: 10, Description: "+10 Intelligence", Icon: HudIconFactory.CreateItemIcon("staff")),
        new("ogre_axe", "Ogre Axe", "AXE", 1000, StrengthBonus: 10, Description: "+10 Strength", Icon: HudIconFactory.CreateItemIcon("ogre_axe")),
        new("blade", "Blade of Alacrity", "BLADE", 1000, AgilityBonus: 10, Description: "+10 Agility", Icon: HudIconFactory.CreateItemIcon("blade")),
        new("ultimate_orb", "Ultimate Orb", "ORB", 2050, 10, 10, 10, Description: "+10 All Stats", Icon: HudIconFactory.CreateItemIcon("ultimate_orb")),
        new("mystic_staff", "Mystic Staff", "MYSTIC", 2700, IntelligenceBonus: 25, Description: "+25 Intelligence", Icon: HudIconFactory.CreateItemIcon("mystic_staff")),
        new("reaver", "Reaver", "REAVER", 2800, StrengthBonus: 25, Description: "+25 Strength", Icon: HudIconFactory.CreateItemIcon("reaver")),
        new("eaglesong", "Eaglesong", "EAGLE", 2800, AgilityBonus: 25, Description: "+25 Agility", Icon: HudIconFactory.CreateItemIcon("eaglesong")),
    };

    public override void _Ready()
    {
        Visible = false;
        BuildUI();
    }

    public void Setup(HeroController hero)
    {
        _hero = hero;
    }

    public void Toggle()
    {
        _isOpen = !_isOpen;
        Visible = _isOpen;
        if (_isOpen) UpdateGold();
    }

    void BuildUI()
    {
        CustomMinimumSize = new Vector2(500, 500);
        SetAnchorsPreset(LayoutPreset.Center);
        Position = new Vector2(-250, -250);

        var panelStyle = new StyleBoxFlat();
        panelStyle.BgColor = new Color(0.08f, 0.08f, 0.12f, 0.95f);
        panelStyle.CornerRadiusTopLeft = 8;
        panelStyle.CornerRadiusTopRight = 8;
        panelStyle.CornerRadiusBottomLeft = 8;
        panelStyle.CornerRadiusBottomRight = 8;
        panelStyle.BorderColor = new Color(0.3f, 0.35f, 0.4f, 0.6f);
        panelStyle.BorderWidthBottom = 2;
        panelStyle.BorderWidthTop = 2;
        panelStyle.BorderWidthLeft = 2;
        panelStyle.BorderWidthRight = 2;
        panelStyle.ContentMarginLeft = 15;
        panelStyle.ContentMarginRight = 15;
        panelStyle.ContentMarginTop = 15;
        panelStyle.ContentMarginBottom = 15;
        AddThemeStyleboxOverride("panel", panelStyle);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);
        AddChild(vbox);

        // Header
        var header = new HBoxContainer();
        var title = new Label();
        title.Text = "SHOP";
        title.AddThemeFontSizeOverride("font_size", 24);
        title.AddThemeColorOverride("font_color", new Color(1, 0.85f, 0.2f));
        header.AddChild(title);

        var spacer = new Control();
        spacer.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(spacer);

        _goldLabel = new Label();
        _goldLabel.Text = "Gold: 0";
        _goldLabel.AddThemeFontSizeOverride("font_size", 20);
        _goldLabel.AddThemeColorOverride("font_color", new Color(1, 0.85f, 0.2f));
        header.AddChild(_goldLabel);

        var closeBtn = new Button();
        closeBtn.Text = "X";
        closeBtn.CustomMinimumSize = new Vector2(30, 30);
        closeBtn.Pressed += () => Toggle();
        header.AddChild(closeBtn);

        vbox.AddChild(header);

        // Scroll + Grid
        var scroll = new ScrollContainer();
        scroll.SizeFlagsVertical = SizeFlags.ExpandFill;
        vbox.AddChild(scroll);

        _itemGrid = new GridContainer();
        _itemGrid.Columns = 4;
        _itemGrid.AddThemeConstantOverride("h_separation", 8);
        _itemGrid.AddThemeConstantOverride("v_separation", 8);
        scroll.AddChild(_itemGrid);

        foreach (var item in Items)
        {
            var btn = new Button();
            btn.CustomMinimumSize = new Vector2(105, 60);
            btn.Text = $"{item.Name}\n{item.Cost}g";
            btn.AddThemeFontSizeOverride("font_size", 11);

            var style = new StyleBoxFlat();
            style.BgColor = new Color(0.15f, 0.15f, 0.2f, 1);
            style.CornerRadiusTopLeft = 4;
            style.CornerRadiusTopRight = 4;
            style.CornerRadiusBottomLeft = 4;
            style.CornerRadiusBottomRight = 4;
            btn.AddThemeStyleboxOverride("normal", style);
            btn.AddThemeColorOverride("font_color", Colors.White);

            var itemDef = item;
            btn.Pressed += () => BuyItem(itemDef);
            btn.MouseEntered += () => ShowTooltip(itemDef);

            _itemGrid.AddChild(btn);
        }

        // Tooltip
        _tooltipLabel = new Label();
        _tooltipLabel.Text = "";
        _tooltipLabel.AddThemeFontSizeOverride("font_size", 13);
        _tooltipLabel.AddThemeColorOverride("font_color", new Color(0.8f, 0.8f, 0.85f));
        _tooltipLabel.AutowrapMode = TextServer.AutowrapMode.Word;
        vbox.AddChild(_tooltipLabel);
    }

    void BuyItem(InventoryItem item)
    {
        if (_hero == null) return;
        if (!_hero.SpendGold(item.Cost))
        {
            GD.Print("Not enough gold!");
            return;
        }

        if (!_hero.TryAddItem(item, out var slot))
        {
            _hero.AddGold(item.Cost);
            GD.Print("Inventory is full!");
            return;
        }

        UpdateGold();
        GD.Print($"Purchased {item.Name} -> {slot}");
    }

    void ShowTooltip(InventoryItem item)
    {
        if (_tooltipLabel != null)
            _tooltipLabel.Text = $"{item.Name} ({item.Cost}g) — {item.Description}";
    }

    void UpdateGold()
    {
        if (_goldLabel != null && _hero != null)
            _goldLabel.Text = $"Gold: {(int)_hero.Gold}";
    }
}
