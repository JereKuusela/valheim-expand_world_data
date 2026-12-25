- v1.87
  - Adds some experimental support with Worldhalla (Riverheim) for world data altitude checks.
  - Fixes `Check per player` setting starting events without `customInterval` immediately.
  - Fixes `Check per player` setting only rolling custom interval events for a single player.
  - Fixes `Multiple events` carrying over events to another world.
  - Fixes event chance and interval settings not applying without world reload.
  - Fixes `Multiple events` not saving the running events.
  - Fixes long biome names not showing up properly when discovered. Thanks JPValheim!
  - Fixes initial loading screen ending before pregeneration steps finish. Thanks JPValheim!
  - Lots of small optimizations. Thanks JPValheim!

- v1.86
  - Adds shader fix for Deep North snow. Thanks Wubarrk, Radamanto, Pacifist and JPValheim!
  - Adds settings for the Deep North and Ashlands rings (radius, offset, wobble amount, wobble frequency).
  - Adds new field `snow` to world yaml for additional snow circles.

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
