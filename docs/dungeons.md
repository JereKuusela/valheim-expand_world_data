# Dungeons

Dungeons are generated from rooms by dungeon generators.

## Configuration

The file `expand_dungeons.yaml` is created automatically when loading a world. Enable or disable dungeons from the config using the `Dungeon data` setting. This is a server side feature, clients don't have access to this data.

Command `ew_dungeons` can be used to list available rooms for each dungeon.

### Dungeon Fields

- name: Name of the dungeon generator.
- algorithm: Type of the dungeon. Possible values are `Dungeon`, `CampGrid` or `CampRadial`.
- bounds (default: `64`): Maximum size of the dungeon in meters. Format is `x,z,y` or a single number for all directions.
  - Reasonable maximum is 3 zones which is 192 meters.
  - Note: Zone size is 64m x 64m. So values above that causes overflow to the adjacent zones.
  - Note: Dungeons have an environment cube that has 64 meter size. This is automatically scaled, unless running in the server side only mode.
- randomSeed (default: `false`): If true, the generation result is always different instead of depending on the dungeon coordinates.
- themes: List of available room sets separated by ",".
  - For example `SunkenCrypt,ForestCrypt` would use both sets.
  - Internal numeric values are supported too.
  - First custom theme has internal number 262144, with next one doubling each time.
- maxRooms (default: `1`): Maximum amount of rooms. Only for Dungeon and CampRadial.
- minRooms (default: `1`): Minimum amount of rooms. Only for Dungeon and CampRadial.
  - For `CampRadial`, this is the minimum requested count. Terrain and collisions can leave fewer rooms.
- minRequiredRooms (default: `1`): Minimum amount of rooms in the required list. Only for Dungeon and CampRadial.
- requiredRooms: List of required rooms. Generator stops after required rooms and minimum amount of rooms are placed. Use command `ew_rooms` to print list of rooms.
- roomLimits: Per-room limits for dungeon generation.
  - Format is room name as the key and a list of limits as the value.
  - Available limits are `min`, `required` and `max`.
  - min: Dungeon is regenerated if the amount is not reached. Retries are limited by `maxRetries`.
  - required: Similar to `requiredRooms`. When all required limits are reached, generation can stop early after `minRooms`.
    - If `minRooms` matches `maxRooms` then this has no effect.
  - max: Room is removed from available rooms once the amount is reached.
- maxRetries (default: `10`): Maximum amount of generation retries when minimum room limit requirements are not met.
- excludedRooms: List of rooms removed from the available rooms.
- roomWeights (default: `false`): Changes how rooms are randomly selected. Only for Dungeon.
  - If false, every room has the same chance to be selected (`weight` field is ignored).
  - If false, end cap is selected based on the highest `endCapPriority` field (`weight` field is not used).
- doorChance (default: `0`): Chance for a door to be placed. Only for Dungeon.
- doorTypes: List of possible doors. Each door has the same chance of being selected.
  - prefab: Identifier of the door object.
  - connectionType: Type of the door connection.
  - chance (default: `0`): Chance to be spawned if this door is selected. IF zero, the general `doorChance` is used instead.
- maxTilt (default: `90` degrees): Maximum terrain angle. Only for CampGrid and CampRadial.
- perimeterSections (default: `0`): Amount of perimeter walls to spawn. Only for CampRadial.
- perimeterBuffer (default: `0` meters): Size of the perimeter area around the camp. Only for CampRadial.
- campRadiusMin (default: `0` meters): Minimum radius of the camp. Only for CampRadial.
- campRadiusMax (default: `0` meters): Maximum radius of the camp. Only for CampRadial.
- minAltitude (default: `0` meters): Minimum altitude for the room. Only for CampRadial.
- gridSize (default: `0`): Size of the grid. Only for CampGrid.
- tileWidth (default: `0` meters): Size of a single tile. Only for CampGrid.
- spawnChance (default: `1`): Chance for each tile to spawn. Only for CampGrid.
- interiorTransform (default: `false`): Makes the dungeon to be generated at specific position instead of straight above the entrance.
  - This gives more room to fill out the entire zone.
  - The position is determined by the location entrance, so this only works if the location supports it.
  - Currently there is no need to change this setting, but you may need to change this if you change the entrance location.
- addBaseSeedToRandomSpawn (default: `false`): If true, the dungeon base seed is included in the random spawner seeds.
- objectData: Replaces object data in the dungeon.
  - See [Object data](custom-objects.md#object-data) for details.
- objectSwap: Changes dungeon objects to other objects.
  - See [Object swaps](custom-objects.md#object-swaps) for details.
  - Note: If a room has object swaps, the dungeon swaps are applied first.

## Examples

Larger dungeon:

```yaml
- name: DG_ForestCrypt
  algorithm: Dungeon
  bounds: 128,64,128
  minRooms: 30
  maxRooms: 40
```

Room limits:

```yaml
- name: DG_ForestCrypt
  algorithm: Dungeon
  maxRetries: 100
  roomLimits:
    forestcrypt_Chasm01: min 3
    forestcrypt_room_16: max 1
    forestcrypt_new_BurialChamber01: required 2, max 5
```
