using UnityEngine;

namespace AshenCrown
{
    public enum Area : byte { Courtyard, Forest, Marsh, Frostpeak, Catacombs, Forge, Castle, Citadel, Wastes, Undercroft, EmberThrone, Count }   // Count as a portal = leave the run victorious
    public enum Weather : byte { None, Rain, Snow, Ash, Mist, Embers, Dust }

    /// <summary>How an area looks, sounds and fights. Every floor of a run is one area.</summary>
    public class Biome
    {
        public Area id;
        public Area? lookAs;                // Act 2 areas are built and dressed like an Act 1 area
        public Area look => lookAs ?? id;
        public bool Act2 => id >= Area.Citadel;
        public string name, subtitle;
        public bool outdoor;
        public string sky;                  // Resources/Art/Sky/<sky>.hdr (outdoor)
        public float skyExposure = 1f, skyRotation;
        public Color sun = Color.white; public float sunIntensity = 1f; public Vector3 sunEuler = new Vector3(30, 40, 0);
        public Color ambient = new Color(0.2f, 0.19f, 0.22f); public float ambientBoost = 1f;
        public Color fog = new Color(0.03f, 0.03f, 0.03f); public float fogDensity = 0.022f;
        public Weather weather;
        public string floor, path, hills, wall, ceiling;   // T_<texture> materials
        public float wet;                   // 0..1 extra gloss on the ground (rain, marsh)
        public float heightFog = 0.015f;
        // colour grade: tint of dark tones, tint of bright tones, saturation
        public Color gradeLo = Color.white, gradeHi = Color.white; public float gradeSat = 1f;     // low-lying fog density at floor level (post effect)
        public string[] bigProps, smallProps, ground;      // trees / rocks, clutter, grass / plants
        public EnemyType[] enemies;
        public EnemyType boss;
        public string music = "music_dungeon_1";
        public bool torches = true;
        public string ambience;             // Resources/Audio/<ambience>_1 loop
        public float ambienceVolume = 0.5f;

        public static readonly Biome[] All =
        {
            new Biome
            {
                id = Area.Courtyard, gradeLo = new Color(0.93f, 0.96f, 1.06f), gradeHi = new Color(1.04f, 0.98f, 0.9f), gradeSat = 0.95f, heightFog = 0.012f, ambience = "amb_fire", ambienceVolume = 0.35f, name = "The Ashen Courtyard", subtitle = "The castle grounds burn under siege", outdoor = true,
                sky = "belfast_sunset_puresky", skyExposure = 0.55f, sun = new Color(1f, 0.72f, 0.52f), sunIntensity = 0.95f, sunEuler = new Vector3(16, 250, 0),
                ambient = new Color(0.32f, 0.24f, 0.22f), fog = new Color(0.32f, 0.2f, 0.15f), fogDensity = 0.012f, weather = Weather.Ash,
                floor = "T_cobblestone_floor_08", path = "T_mossy_cobblestone", hills = "T_brown_mud_leaves_01", wall = "T_castle_brick_07",
                bigProps = new[] { "proc_tree", "dead_tree_trunk", "boulder_01", "rock_moss_set_01", "stone_01" },
                smallProps = new[] { "wine_barrel_01", "wooden_crate_01", "stone_fire_pit", "tree_stump_01" },
                ground = new[] { "grass_bermuda_01", "weed_plant_02", "shrub_02" },
                enemies = new[] { EnemyType.Soldier, EnemyType.Hollow, EnemyType.Cultist, EnemyType.Brute },
                boss = EnemyType.SiegeCaptain,
            },
            new Biome
            {
                id = Area.Forest, gradeLo = new Color(0.9f, 1.0f, 1.0f), gradeHi = new Color(0.98f, 1.02f, 0.96f), gradeSat = 0.88f, heightFog = 0.03f, ambience = "amb_rain", name = "Blackwood", subtitle = "A drowned wood of dead trees and mist", outdoor = true,
                sky = "misty_pines", skyExposure = 0.45f, sun = new Color(0.75f, 0.8f, 0.85f), sunIntensity = 0.55f, sunEuler = new Vector3(40, 120, 0),
                ambient = new Color(0.22f, 0.25f, 0.24f), fog = new Color(0.2f, 0.23f, 0.23f), fogDensity = 0.03f, weather = Weather.Rain, wet = 0.6f,
                floor = "T_forest_ground_04", path = "T_forest_leaves_02", hills = "T_leafy_grass", wall = "T_mossy_rock",
                bigProps = new[] { "proc_tree", "proc_tree", "proc_tree", "dead_tree_trunk", "dead_tree_trunk_02", "root_cluster_01", "root_cluster_02", "tree_stump_02", "rock_moss_set_02", "rock_09" },
                smallProps = new[] { "tree_stump_02", "shrub_01", "rock_09", "moss_01", "dry_branches_medium_01" },
                ground = new[] { "fern_02", "grass_medium_01", "nettle_plant", "shrub_02", "shrub_03", "shrub_04", "grass_bermuda_01" },
                enemies = new[] { EnemyType.Bandit, EnemyType.Skulker, EnemyType.Ghoul, EnemyType.Brute },
                boss = EnemyType.Huntmaster,
            },
            new Biome
            {
                id = Area.Marsh, gradeLo = new Color(0.86f, 1.02f, 0.97f), gradeHi = new Color(0.95f, 1.05f, 0.9f), gradeSat = 0.82f, heightFog = 0.045f, ambience = "amb_swamp", name = "The Drowned Marsh", subtitle = "Black water under a moonless sky", outdoor = true,
                sky = "misty_pines", skyExposure = 0.2f, skyRotation = 120f, sun = new Color(0.55f, 0.65f, 0.85f), sunIntensity = 0.45f, sunEuler = new Vector3(35, 30, 0),
                ambient = new Color(0.12f, 0.16f, 0.2f), ambientBoost = 1.7f, fog = new Color(0.06f, 0.09f, 0.1f), fogDensity = 0.04f, weather = Weather.Mist, wet = 0.5f,
                floor = "T_mud_forest", path = "T_muddy_tracks", hills = "T_brown_mud_02", wall = "T_rock_pitted_mossy",
                bigProps = new[] { "proc_tree", "proc_tree", "dead_tree_trunk_02", "root_cluster_01", "dead_tree_trunk" },
                smallProps = new[] { "tree_stump_01", "moss_01", "stone_01" },
                ground = new[] { "weed_plant_02", "grass_medium_01", "nettle_plant" },
                enemies = new[] { EnemyType.Wretch, EnemyType.Crawler, EnemyType.Ghoul, EnemyType.Cultist },
                boss = EnemyType.BogMother,
            },
            new Biome
            {
                id = Area.Frostpeak, gradeLo = new Color(0.86f, 0.95f, 1.14f), gradeHi = new Color(0.97f, 1.0f, 1.06f), gradeSat = 0.88f, heightFog = 0.02f, ambience = "amb_wind", name = "Frostpeak Pass", subtitle = "Wind and ice on the mountain road", outdoor = true,
                sky = "horn-koppe_snow", skyExposure = 0.6f, sun = new Color(0.85f, 0.9f, 1f), sunIntensity = 0.9f, sunEuler = new Vector3(25, 200, 0),
                ambient = new Color(0.32f, 0.36f, 0.42f), fog = new Color(0.6f, 0.65f, 0.72f), fogDensity = 0.03f, weather = Weather.Snow,
                floor = "T_snow_02", path = "T_snow_floor", hills = "T_snow_02", wall = "T_rock_wall_08",
                bigProps = new[] { "proc_fir", "proc_fir", "proc_fir", "proc_fir", "rock_face_01", "namaqualand_boulder_04", "boulder_01", "rock_09", "proc_tree" },
                smallProps = new[] { "stone_01", "rock_09", "tree_stump_01" },
                ground = new string[0],   // grass tufts read as dark specks on snow
                enemies = new[] { EnemyType.Wraith, EnemyType.Hollow, EnemyType.Skulker, EnemyType.Brute },
                boss = EnemyType.RimeWarden, torches = false,
            },
            new Biome
            {
                id = Area.Catacombs, gradeLo = new Color(0.94f, 0.95f, 1.06f), gradeHi = new Color(1.04f, 1.0f, 0.92f), gradeSat = 0.88f, heightFog = 0.018f, ambience = "amb_cave", name = "The Catacombs", subtitle = "Bones of a thousand years", outdoor = false,
                ambient = new Color(0.14f, 0.13f, 0.12f), fog = new Color(0.02f, 0.02f, 0.02f), fogDensity = 0.035f, weather = Weather.Dust,
                floor = "T_stone_pathway", path = "T_stone_pathway", wall = "T_old_stone_wall", ceiling = "T_rock_wall_02",
                smallProps = new[] { "wooden_candlestick", "wooden_crate_01" },
                enemies = new[] { EnemyType.SkeletonArcher, EnemyType.Crawler, EnemyType.Hollow, EnemyType.SkeletonArcher },
                boss = EnemyType.BoneAbbot,
            },
            new Biome
            {
                id = Area.Forge, gradeLo = new Color(0.96f, 0.95f, 1.02f), gradeHi = new Color(1.04f, 0.98f, 0.9f), gradeSat = 0.92f, heightFog = 0.01f, ambience = "amb_fire", name = "The Ember Forge", subtitle = "Where the king's armies were made", outdoor = false,
                ambient = new Color(0.17f, 0.11f, 0.09f), fog = new Color(0.1f, 0.04f, 0.02f), fogDensity = 0.025f, weather = Weather.Embers,
                floor = "T_cracked_red_ground", path = "T_burned_ground_01", wall = "T_rock_wall_15", ceiling = "T_rock_wall_02",
                smallProps = new[] { "wine_barrel_01", "wooden_crate_01", "stone_fire_pit" },
                enemies = new[] { EnemyType.Golem, EnemyType.Cultist, EnemyType.Hollow, EnemyType.Golem },
                boss = EnemyType.Forgemaster,
            },
            new Biome
            {
                id = Area.Castle, gradeLo = new Color(0.95f, 0.92f, 1.02f), gradeHi = new Color(1.06f, 0.98f, 0.9f), gradeSat = 1.0f, heightFog = 0.012f, ambience = "amb_cave", ambienceVolume = 0.25f, name = "The Throne of Ash", subtitle = "The Ashen King waits", outdoor = false,
                ambient = new Color(0.2f, 0.19f, 0.22f), fog = new Color(0.035f, 0.028f, 0.025f), fogDensity = 0.022f,
                floor = "T_stone_tiles_02", path = "T_stone_tiles_02", wall = "T_castle_wall_slates", ceiling = "T_castle_wall_slates",
                smallProps = new[] { "wine_barrel_01", "wooden_crate_01", "wooden_candlestick", "wooden_bookshelf_worn" },
                enemies = new[] { EnemyType.Hollow, EnemyType.Ghoul, EnemyType.Cultist, EnemyType.Brute },
                boss = EnemyType.AshenKing,
            },

            // ---- Act 2
            new Biome
            {
                id = Area.Citadel, lookAs = Area.Courtyard, gradeLo = new Color(0.9f, 0.88f, 1.05f), gradeHi = new Color(1.1f, 0.92f, 0.8f), gradeSat = 1.0f, heightFog = 0.02f, ambience = "amb_fire", ambienceVolume = 0.5f,
                name = "The Burning Citadel", subtitle = "The crown is broken and the castle burns", outdoor = true,
                sky = "moonless_golf", skyExposure = 0.35f, sun = new Color(1f, 0.5f, 0.3f), sunIntensity = 0.55f, sunEuler = new Vector3(12, 300, 0),
                ambient = new Color(0.3f, 0.15f, 0.12f), ambientBoost = 1.4f, fog = new Color(0.22f, 0.08f, 0.05f), fogDensity = 0.02f, weather = Weather.Embers,
                floor = "T_cobblestone_floor_08", path = "T_burned_ground_01", hills = "T_burned_ground_01", wall = "T_castle_brick_07",
                bigProps = new[] { "proc_tree", "dead_tree_trunk", "boulder_01", "stone_01" },
                smallProps = new[] { "wine_barrel_01", "wooden_crate_01", "stone_fire_pit" },
                ground = new[] { "weed_plant_02" },
                enemies = new[] { EnemyType.Legionnaire, EnemyType.Soldier, EnemyType.Cultist, EnemyType.Golem },
                boss = EnemyType.CinderMarshal, music = "music_dungeon_1",
            },
            new Biome
            {
                id = Area.Wastes, lookAs = Area.Forest, gradeLo = new Color(0.92f, 0.94f, 1.0f), gradeHi = new Color(1.08f, 1.0f, 0.9f), gradeSat = 0.7f, heightFog = 0.028f, ambience = "amb_wind", ambienceVolume = 0.6f,
                name = "The Ashfall Wastes", subtitle = "Grey dunes over the bones of giants", outdoor = true,
                sky = "belfast_sunset_puresky", skyExposure = 0.28f, skyRotation = 200f, sun = new Color(0.9f, 0.8f, 0.7f), sunIntensity = 0.5f, sunEuler = new Vector3(20, 160, 0),
                ambient = new Color(0.26f, 0.25f, 0.24f), fog = new Color(0.3f, 0.28f, 0.26f), fogDensity = 0.022f, weather = Weather.Ash,
                floor = "T_burned_ground_01", path = "T_brown_mud_rocks_01", hills = "T_burned_ground_01", wall = "T_rock_wall_08",
                bigProps = new[] { "dead_tree_trunk", "dead_tree_trunk_02", "rock_face_01", "namaqualand_boulder_04", "boulder_01", "rock_09" },
                smallProps = new[] { "stone_01", "rock_09", "tree_stump_01" },
                ground = new string[0],
                enemies = new[] { EnemyType.Damned, EnemyType.Crawler, EnemyType.Wraith, EnemyType.Brute },
                boss = EnemyType.AshColossus,
            },
            new Biome
            {
                id = Area.Undercroft, lookAs = Area.Catacombs, gradeLo = new Color(0.86f, 0.98f, 1.05f), gradeHi = new Color(0.95f, 1.02f, 1.0f), gradeSat = 0.8f, heightFog = 0.04f, ambience = "amb_cave",
                name = "The Sunken Undercroft", subtitle = "Black water fills the vaults under the castle", outdoor = false,
                ambient = new Color(0.13f, 0.17f, 0.18f), ambientBoost = 1.45f, fog = new Color(0.025f, 0.045f, 0.05f), fogDensity = 0.032f, weather = Weather.Mist, wet = 0.7f,
                floor = "T_mossy_cobblestone", path = "T_stone_pathway", wall = "T_rock_pitted_mossy", ceiling = "T_rock_wall_02",
                smallProps = new[] { "wooden_candlestick", "wooden_crate_01" },
                enemies = new[] { EnemyType.Wretch, EnemyType.Damned, EnemyType.SkeletonArcher, EnemyType.Legionnaire },
                boss = EnemyType.DrownedAbbess,
            },
            new Biome
            {
                id = Area.EmberThrone, lookAs = Area.Castle, gradeLo = new Color(0.95f, 0.88f, 0.98f), gradeHi = new Color(1.12f, 0.95f, 0.82f), gradeSat = 1.05f, heightFog = 0.012f, ambience = "amb_fire", ambienceVolume = 0.35f,
                name = "The Throne of Embers", subtitle = "What the crown was hiding", outdoor = false,
                ambient = new Color(0.22f, 0.12f, 0.1f), fog = new Color(0.08f, 0.03f, 0.02f), fogDensity = 0.022f, weather = Weather.Embers,
                floor = "T_cracked_red_ground", path = "T_stone_tiles_02", wall = "T_castle_wall_slates", ceiling = "T_castle_wall_slates",
                smallProps = new[] { "wine_barrel_01", "wooden_candlestick" },
                enemies = new[] { EnemyType.Legionnaire, EnemyType.Damned, EnemyType.Cultist, EnemyType.Golem },
                boss = EnemyType.EmberCrown,
            },
        };

        public static Biome Get(Area a) => All[(int)a];
        public static readonly Area[] Middle = { Area.Forest, Area.Marsh, Area.Frostpeak, Area.Catacombs, Area.Forge };
    }
}
