# Hero Data Format

Use JSON for hero content.

Why JSON now:
- easy to diff in git
- easy to duplicate when creating a new hero
- no database dependency for local builds
- works well for static game content

Use a database later only if you need:
- in-game editor or admin panel
- live balance updates from a backend
- user-generated or remote content

## Files

- Catalog: `res://data/heroes/catalog.json`
- One file per hero: `res://data/heroes/<hero_id>.json`

## Required Structure

```json
{
  "identity": {
    "heroId": "storm_knight",
    "displayName": "Storm Knight",
    "title": "The Tempest Vanguard",
    "description": "Short lore and gameplay summary.",
    "roles": ["Carry", "Offlaner"]
  },
  "visuals": {
    "modelPath": "res://assets/units/heroes/Storm Knight/storm_knight.glb",
    "modelScale": 3.0,
    "modelOffset": { "x": 0.0, "y": 0.0, "z": 0.0 },
    "modelRotationDegrees": { "x": 0.0, "y": 180.0, "z": 0.0 },
    "collisionRadius": 0.9,
    "collisionHeight": 2.8,
    "attackProjectile": {
      "scenePath": "",
      "scale": 1.0,
      "speed": 0.0,
      "launchHeight": 0.0
    }
  },
  "combat": {
    "primaryAttribute": "Strength",
    "attackType": "Melee",
    "defenseType": "Hero",
    "canFly": false,
    "turnRate": 0.6,
    "attackRange": 5.0,
    "attackRadius": 1.5
  },
  "stats": {
    "baseStrength": 24.0,
    "baseAgility": 18.0,
    "baseIntelligence": 16.0,
    "strengthGain": 3.1,
    "agilityGain": 1.8,
    "intelligenceGain": 1.7,
    "baseHealth": 200.0,
    "baseMana": 75.0,
    "baseMoveSpeed": 8.6,
    "baseAttackDamage": 35.0,
    "baseAttackSpeed": 1.7,
    "baseArmor": 2.0,
    "baseHpRegen": 1.0,
    "baseManaRegen": 0.5
  },
  "abilities": {
    "ids": ["raging_cleave", "stone_skin", "ground_slam", "berserkers_fury"]
  },
  "portrait": {
    "useLivePortrait": true,
    "texturePath": "",
    "modelOffset": { "x": 0.0, "y": 0.0, "z": 0.0 },
    "cameraOffset": { "x": 0.0, "y": 0.0, "z": 0.0 },
    "lookAtOffset": { "x": 0.0, "y": 0.0, "z": 0.0 },
    "cameraFov": 0.0
  },
  "animations": {
    "idle": ["Idle"],
    "run": ["Run"],
    "jump": [],
    "landing": [],
    "attack": ["Attack"],
    "death": "Death",
    "skill1": ["Skill1"],
    "skill2": ["Skill2"],
    "skill3": ["Skill3"],
    "ultimate": ["Ultimate"],
    "spawn": "",
    "recall": "",
    "stun": "",
    "taunt": ""
  },
  "audio": {
    "attack": [],
    "footsteps": [],
    "skill1": [],
    "skill2": [],
    "skill3": [],
    "ultimate": [],
    "death": [],
    "spawn": [],
    "taunt": []
  }
}
```

## Add A New Hero

1. Duplicate an existing hero JSON file.
2. Change `identity.heroId`.
3. Update model paths, stats, animations, and `abilities.ids`.
4. Add the new file path to `res://data/heroes/catalog.json`.
5. If the hero needs a brand-new skill, add a new ability class in C# and register its id in `HeroAbilityFactory`.
