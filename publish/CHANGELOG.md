- v1.86
  - Adds settings for the Deep North and Ashlands rings (radius, offset, wobble as multipliers of the world radius).

- v1.85
  - Fixes location and vegetation ID sync issues (shared code with UW and SDC). Thanks JPValheim!
  - Fixes zero chance checks passing very rarely. Thanks Maxime!
  - Fixes prefab cache being state after value group changed. Thanks Maxime!

- v1.84
  - Adds new setting for single player to enable extra loading delay before initial spawn.
  - Changes "Enable data" settings to tri-state (On, Off, Automatic). Off disables automatic enabling.

- v1.83
  - Adds automatic fill for new alternative biomes.
  - Fixes compatibility issue with unknown mod.

- v1.82
  - Adds support for numeric `clearArea` in locations yaml.
  - Fixed for the new update. Thanks Maxime!

- v1.81
  - Adds support for clients having the mod installed even if the server does not require it. Thanks JPValheim!
  - Adds support for weights in blueprints. Similar to chance, but only one object of the group appears.
  - Fixes blueprint terrain not working from nested blueprints.
  - Fixes blueprint terrain not working for vegetation.
  - Fixes compatibility issue with Location Placement Accelerator mod.
  - Fixes lava damage being based on water boiling, now only depends on the biome lava field.
  - Fixes alternative biome location block not working. Thanks Maxime!
  - Improves performance of water boiling and lava checks.
  - Improves handling of missing or inaccessible directories. Thanks Maxime!

- v1.80
  - Adds persistent event support (`expand_persistent_events.yaml`).
  - Fixes error when environment aurora blending exceeded Unity's limit.
  - Improves compatibility with other mods. Thanks Warp!
