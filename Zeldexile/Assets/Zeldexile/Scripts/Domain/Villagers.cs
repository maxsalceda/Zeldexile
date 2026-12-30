using System;
using System.Collections.Generic;
using Zeldexile.Domain.Regions;

namespace Zeldexile.Domain
{
    /// <summary>What a villager does at a post.</summary>
    public enum Duty
    {
        Stand, Chat, Sit, Drink, Stir, Sweep, Pick, Weed, Play, Sleep,
        /// <summary>The people of the first camp: a pipe, a fan, the anvil, a lollipop, the cauldron.</summary>
        Smoke, Fan, Smith, Lick, Brew,
        /// <summary>By night, already dressed for bed: thoughtful on its edge, or on top of it with the legs crossed.</summary>
        Muse, Cross,
        /// <summary>Plaits the hair that hangs from a head of wood, humming.</summary>
        Braid
    }

    /// <summary>
    /// A place where a villager does something: a named place of a house (the bar, a bed, a rocking chair), a spot by one
    /// of the sites of the valley, or a tree of an orchard.
    /// </summary>
    public sealed class Post
    {
        public readonly Duty Duty;
        /// <summary>Id of the building, or null outdoors.</summary>
        public readonly string House;
        /// <summary>Name of the place inside that building.</summary>
        public readonly string Perch;
        public readonly float U, V, Yaw;
        /// <summary>Height of the seat over the ground; 0 on foot.</summary>
        public readonly float Seat;
        /// <summary>Which fruit tree around (U, V), counting from the nearest; -1 when it is not a tree.</summary>
        public readonly int Tree;
        /// <summary>In a tent or under a roof that is not a building.</summary>
        public readonly bool Roof;
        /// <summary>Colour of the quilt (red, green, blue) when the post is a bed outside the houses, or null.</summary>
        public readonly float[] Quilt;

        private Post(Duty duty, string house, string perch, float u, float v, float yaw, float seat, int tree, bool roof = false, float[] quilt = null)
        {
            Duty = duty; House = house; Perch = perch; U = u; V = v; Yaw = yaw; Seat = seat; Tree = tree; Roof = roof; Quilt = quilt;
        }

        /// <summary>Under a roof: rain does not send anybody away from it.</summary>
        public bool Covered => Roof || House != null && Perch != "banco_fora" && Perch != "porta" && Perch != "terreiro" && Perch != "prosa";
        /// <summary>How long the duty goes on before the next post of the same stretch (hours of the game; one is a minute).</summary>
        public float Turn => Duty == Duty.Play ? 0.28f : Duty == Duty.Sweep ? 0.7f : 0.85f;
        /// <summary>Two people never share a key at the same hour.</summary>
        public string Key => House != null ? House + "/" + Perch : Tree >= 0 ? $"pomar {U:0},{V:0} #{Tree}" : $"{U:0.0},{V:0.0}";

        public static Post In(string house, string perch, Duty duty) => new Post(duty, house, perch, 0f, 0f, 0f, 0f, -1);

        /// <summary>Metres to the right and front of a site, in its own axes, and where to look from there.</summary>
        public static Post By(ValleySiteKind kind, float right, float front, float yaw, Duty duty, float seat = 0f)
        {
            foreach (var site in ValleySites.Of("vale_inicial"))
            {
                if (site.Kind != kind) continue;
                var a = site.Yaw * Math.PI / 180.0;
                float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
                return new Post(duty, null, null, site.U + c * right + s * front, site.V - s * right + c * front, site.Yaw + yaw, seat, -1);
            }

            throw new ArgumentException("Lugar desconhecido: " + kind);
        }

        /// <summary>Metres to the right and front of a piece of the first camp.</summary>
        public static Post Camp(Encampment.Piece piece, float right, float front, float yaw, Duty duty, float seat = 0f, bool roof = false, float[] quilt = null)
        {
            var (u, v, turn) = piece.At(right, front, yaw);
            return new Post(duty, null, null, u, v, turn, seat, -1, roof, quilt);
        }

        /// <summary>A spot of the valley by its own metres, on open ground: where a body is tried on (BaseTrial).</summary>
        public static Post Here(float u, float v, float yaw, Duty duty, float seat = 0f) => new Post(duty, null, null, u, v, yaw, seat, -1, true);

        public static Post OfTree(float u, float v, int tree) => new Post(Duty.Pick, null, null, u, v, 0f, 0f, tree);
    }

    /// <summary>One stretch of the day: from this hour on, these posts in turns.</summary>
    public sealed class DayStop
    {
        public readonly float From;
        public readonly Post[] Posts;
        public DayStop(float from, params Post[] posts) { From = from; Posts = posts; }
    }

    /// <summary>Somebody who lives in the valley.</summary>
    public sealed class VillagerDefinition
    {
        public readonly string Id, Name, Role;
        /// <summary>Model under Models/Skinned/Moradores.</summary>
        public readonly string Body;
        /// <summary>Colour of the cloth (red, green, blue); null keeps the painting.</summary>
        public readonly float[] Dye;
        /// <summary>Temper of the face: -1 grave, 0 even, 1 always about to smile.</summary>
        public readonly float Cheer;
        /// <summary>Pitch of the voice and pace of the steps (m/s).</summary>
        public readonly float Voice, Pace;
        /// <summary>Written in the count of the moon: forgets a little at every blood moon.</summary>
        public readonly bool Counted;
        /// <summary>Where to wait when it rains and the work is outdoors.</summary>
        public readonly Post Shelter;
        /// <summary>Where this one changes for the night and for the day, behind a curtain; null for whoever sleeps dressed.</summary>
        public readonly Post Nook;
        /// <summary>What a person on one of the two base bodies is made of; null for the ones sculpted in one piece, before 30/12/2026.</summary>
        public readonly VillagerLook Look;
        /// <summary>Sorted by hour; the last one runs over midnight.</summary>
        public readonly DayStop[] Day;

        public VillagerDefinition(string id, string name, string role, string body, float cheer, float[] dye, float voice, float pace,
            Post shelter, DayStop[] day, bool counted = true, Post nook = null, VillagerLook look = null)
        {
            Id = id; Name = name; Role = role; Body = body; Cheer = cheer; Dye = dye; Voice = voice; Pace = pace; Shelter = shelter; Day = day; Counted = counted; Nook = nook; Look = look;
        }

        public DayStop At(float hour)
        {
            var now = Day[Day.Length - 1];
            foreach (var stop in Day) if (hour >= stop.From) now = stop;
            return now;
        }

        /// <summary>Where the villager should be at this hour, rain or not.</summary>
        public Post PostAt(float hour)
        {
            var stop = At(hour);
            if (stop.Posts.Length == 1) return stop.Posts[0];
            var since = hour >= stop.From ? hour - stop.From : hour + 24f - stop.From;
            return stop.Posts[(int)(since / stop.Posts[0].Turn) % stop.Posts.Length];
        }

        /// <summary>Hours left in the stretch that holds this hour.</summary>
        public float LeftAt(float hour)
        {
            foreach (var stop in Day) if (stop.From > hour) return stop.From - hour;
            return Day[0].From + 24f - hour;
        }
    }

    /// <summary>The people of the first valley and their days.</summary>
    public static class Villagers
    {
        private const string Tacho = "taberna_do_tacho", Jurema = "casao_da_jurema", Pomar = "casao_dos_pomareiros", Ponte = "taberna_da_ponte",
            Passo = "taberna_do_passo", Barcos = "casao_dos_barqueiros", Fazenda = "casao_da_fazenda", Paiol = "paiol_da_fazenda";
        private const float Bench = 0.48f;

        private static DayStop From(float hour, params Post[] posts) => new DayStop(hour, posts);
        private static Post In(string house, string perch, Duty duty) => Post.In(house, perch, duty);
        private static Post Square(float x, float z, float yaw, Duty duty, float seat = 0f) => Post.By(ValleySiteKind.Square, x, z, yaw, duty, seat);
        private static Post Market(float x, float z, float yaw, Duty duty, float seat = 0f) => Post.By(ValleySiteKind.Market, x, z, yaw, duty, seat);
        private static Post Garden(float x, float z, float yaw, Duty duty) => Post.By(ValleySiteKind.KitchenGarden, x, z, yaw, duty);
        private static Post Pier(float x, float z, float yaw, Duty duty) => Post.By(ValleySiteKind.Pier, x, z, yaw, duty);
        private static Post Harvest(float x, float z, float yaw, Duty duty) => Post.By(ValleySiteKind.Harvest, x, z, yaw, duty);
        private static Post Tree(float u, float v, int tree) => Post.OfTree(u, v, tree);
        private static Post Camp(Encampment.Piece piece, float x, float z, float yaw, Duty duty, float seat = 0f) => Post.Camp(piece, x, z, yaw, duty, seat);
        private static Post Roofed(Encampment.Piece piece, float x, float z, float yaw, Duty duty, float seat = 0f) => Post.Camp(piece, x, z, yaw, duty, seat, true);
        private static Post Bed(Encampment.Piece piece, float x, float z, float yaw, float sunk, params float[] quilt) => Post.Camp(piece, x, z, yaw, Duty.Sleep, 0.575f - sunk, true, quilt);

        /// <summary>Metres to the east and to the north of the middle of the corral.</summary>
        private static Post Yard(float x, float z, float yaw, Duty duty, float seat = 0f) => Post.By(ValleySiteKind.Corral, x, z, yaw, duty, seat);

        /// <summary>The same bed, before sleep.</summary>
        private static Post Upon(Duty duty, Encampment.Piece piece, float x, float z, float yaw, float sunk, params float[] quilt) => Post.Camp(piece, x, z, yaw, duty, 0.575f - sunk, true, quilt);

        public static readonly IReadOnlyList<VillagerDefinition> All = new[]
        {
            // ------------------------------------------------------------ the village of the orchard people
            new VillagerDefinition("zefa", "Dona Zefa", "doceira da Taberna do Tacho", "zefa", 0.50f, null, 1.18f, 1.25f, In(Tacho, "fogo", Duty.Stir), new[]
            {
                From(5.5f, In(Tacho, "fogo", Duty.Stir)),
                From(8f, In(Tacho, "vassoura_1", Duty.Sweep), In(Tacho, "vassoura_2", Duty.Sweep)),
                From(9.5f, In(Tacho, "balcao", Duty.Stand)),
                From(13f, Square(1.2f, 2.6f, -70f, Duty.Chat)),
                From(14.5f, In(Tacho, "fogo", Duty.Stir)),
                From(17f, In(Tacho, "balcao", Duty.Stand)),
                From(22f, In(Tacho, "cama_1", Duty.Sleep))
            }),
            new VillagerDefinition("jurema", "Vó Jurema", "a pomareira mais velha do vale", "jurema", 0.35f, null, 1.06f, 0.95f, In(Jurema, "balanco", Duty.Sit), new[]
            {
                From(5.5f, In(Jurema, "fogao", Duty.Stir)),
                From(7.5f, Garden(-4.1f, 1.4f, 180f, Duty.Weed), Garden(-1.1f, 1.4f, 180f, Duty.Weed)),
                From(10.5f, In(Jurema, "varanda", Duty.Sit)),
                From(13f, In(Jurema, "fogao", Duty.Stir)),
                From(15f, Square(-2.9f, 2.0f, 125f, Duty.Sit, Bench)),
                From(17.5f, In(Jurema, "varanda", Duty.Sit)),
                From(19.5f, In(Jurema, "balanco", Duty.Sit)),
                From(21.5f, In(Jurema, "cama_dono", Duty.Sleep))
            }),
            new VillagerDefinition("tico", "Tico", "o menino dos guizos", "tico", 0.90f, null, 1.55f, 1.30f, In(Jurema, "cadeira", Duty.Sit), new[]
            {
                From(7f, Square(2.6f, 5.0f, 200f, Duty.Play), Square(-3.6f, 5.2f, 160f, Duty.Play), Square(4.0f, -4.6f, -40f, Duty.Play), Square(-1.6f, -4.4f, 20f, Duty.Play)),
                From(10f, Market(1.2f, 1.4f, 180f, Duty.Play), Market(-3.0f, 2.2f, 150f, Duty.Play), Market(3.0f, 5.4f, 200f, Duty.Play)),
                From(12f, In(Jurema, "cabeceira_1", Duty.Sit)),
                From(13.5f, Garden(-2.6f, 3.1f, 180f, Duty.Play), Garden(1.4f, 1.0f, -90f, Duty.Play), Garden(3.0f, 4.4f, 180f, Duty.Play)),
                From(16.5f, Square(-3.6f, 5.2f, 160f, Duty.Play), Square(2.6f, 5.0f, 200f, Duty.Play), Square(-1.6f, -4.4f, 20f, Duty.Play)),
                From(19f, In(Jurema, "cadeira", Duty.Sit)),
                From(20.5f, In(Jurema, "cama_1", Duty.Sleep))
            }, counted: false),
            new VillagerDefinition("hideo", "Seu Hideo", "feirante e fazedor de flechas", "hideo", 0.80f, null, 1.0f, 1.25f, In(Pomar, "balanco", Duty.Sit), new[]
            {
                From(6.5f, In(Pomar, "mesa_1", Duty.Drink)),
                From(7.5f, Market(-3.73f, -2.53f, 24f, Duty.Stand)),
                From(12.5f, Market(-5.3f, 3.6f, 40f, Duty.Drink, Bench)),
                From(13.5f, Market(-3.73f, -2.53f, 24f, Duty.Stand)),
                From(18.5f, In(Tacho, "banqueta_1", Duty.Drink)),
                From(21.5f, In(Pomar, "cama_dono", Duty.Sleep))
            }),
            new VillagerDefinition("tiao", "Tião", "pomareiro", "tiao", 0.45f, null, 0.98f, 1.35f, In(Pomar, "cadeira", Duty.Sit), new[]
            {
                From(6f, In(Pomar, "mesa_2", Duty.Drink)),
                From(7f, Tree(312f, 262f, 0), Tree(312f, 262f, 1), Tree(312f, 262f, 2)),
                From(12f, Square(2.9f, 2.0f, -125f, Duty.Drink, Bench)),
                From(14f, Tree(312f, 262f, 3), Tree(312f, 262f, 4), Tree(312f, 262f, 5)),
                From(18f, In(Tacho, "mesa_1", Duty.Drink)),
                From(21.5f, In(Pomar, "cama_1", Duty.Sleep))
            }),
            new VillagerDefinition("cida", "Cida", "pomareira", "cida", 0.60f, null, 1.22f, 1.35f, In(Pomar, "vassoura_1", Duty.Sweep), new[]
            {
                From(6f, In(Pomar, "fogao", Duty.Stir)),
                From(8f, Tree(408f, 284f, 0), Tree(408f, 284f, 1), Tree(408f, 284f, 2)),
                From(13f, Square(-0.1f, 3.1f, 110f, Duty.Chat)),
                From(14.5f, Market(3.70f, -2.74f, -22f, Duty.Stand)),
                From(18.5f, In(Tacho, "mesa_2", Duty.Drink)),
                From(21f, In(Pomar, "cama_2", Duty.Sleep))
            }),
            new VillagerDefinition("inacio", "Seu Inácio", "hortelão", "tiao", -0.15f, new[] { 0.62f, 0.42f, 0.20f }, 0.84f, 1.10f, In(Pomar, "cabeceira_1", Duty.Sit), new[]
            {
                From(6.5f, Garden(0.1f, 1.4f, 180f, Duty.Weed), Garden(-5.0f, 1.4f, 180f, Duty.Weed), Garden(3.0f, -0.2f, 90f, Duty.Stand)),
                From(11.5f, Square(-0.4f, -3.2f, 0f, Duty.Drink, Bench)),
                From(13.5f, Garden(-2.6f, 1.4f, 180f, Duty.Weed), Garden(0.1f, 1.4f, 180f, Duty.Weed)),
                From(17.5f, In(Tacho, "balanco_1", Duty.Drink)),
                From(21f, In(Pomar, "cama_3", Duty.Sleep))
            }),
            new VillagerDefinition("rosa", "Rosa", "ajudante da Taberna do Tacho", "cida", 0.70f, new[] { 0.66f, 0.17f, 0.26f }, 1.30f, 1.30f, In(Tacho, "salao", Duty.Stand), new[]
            {
                From(6f, Square(3.4f, 0.8f, 250f, Duty.Sweep), Square(-1.4f, 4.2f, 180f, Duty.Sweep), Square(0.9f, -4.6f, 0f, Duty.Sweep)),
                From(9f, Square(-5.69f, -1.51f, 82f, Duty.Stand)),
                From(13f, In(Tacho, "balcao", Duty.Stand)),
                From(14.5f, Square(-5.69f, -1.51f, 82f, Duty.Stand)),
                From(17.5f, In(Tacho, "vassoura_2", Duty.Sweep), In(Tacho, "salao", Duty.Stand)),
                From(21.5f, In(Tacho, "cama_2", Duty.Sleep))
            }),

            // ------------------------------------------------------------ by the Central Bridge
            new VillagerDefinition("damiao", "Damião", "dono da Taberna da Ponte", "damiao", 0.20f, null, 0.72f, 1.25f, In(Ponte, "balcao", Duty.Stand), new[]
            {
                From(6f, In(Ponte, "fogo", Duty.Stir)),
                From(8.5f, In(Ponte, "vassoura_1", Duty.Sweep), In(Ponte, "vassoura_2", Duty.Sweep)),
                From(10f, In(Ponte, "balcao", Duty.Stand)),
                From(14f, In(Ponte, "prosa", Duty.Chat)),
                From(15.5f, In(Ponte, "balcao", Duty.Stand)),
                From(22.5f, In(Ponte, "cama_1", Duty.Sleep))
            }),
            new VillagerDefinition("nonato", "Nonato", "viajante de passagem", "tiao", 0.40f, new[] { 0.56f, 0.16f, 0.13f }, 1.05f, 1.35f, In(Ponte, "balanco_1", Duty.Sit), new[]
            {
                From(7f, In(Ponte, "mesa_1", Duty.Drink)),
                From(9f, In(Ponte, "banco_fora", Duty.Sit)),
                From(12f, In(Ponte, "banqueta_1", Duty.Drink)),
                From(14f, In(Ponte, "terreiro", Duty.Chat)),
                From(15.5f, In(Ponte, "banco_fora", Duty.Sit)),
                From(18.5f, In(Ponte, "balanco_1", Duty.Drink)),
                From(22f, In(Ponte, "cama_2", Duty.Sleep))
            }),

            // ------------------------------------------------------------ on the way to the western pass
            new VillagerDefinition("bento", "Bento", "tropeiro e dono da Taberna do Passo", "bento", -0.45f, null, 0.80f, 1.30f, In(Passo, "balanco_1", Duty.Sit), new[]
            {
                From(6f, In(Passo, "banco_fora", Duty.Drink)),
                From(8f, In(Passo, "porta", Duty.Stand)),
                From(10f, In(Passo, "balcao", Duty.Stand)),
                From(13f, In(Passo, "mesa_1", Duty.Drink)),
                From(14.5f, In(Passo, "terreiro", Duty.Stand)),
                From(16.5f, In(Passo, "balcao", Duty.Stand)),
                From(20.5f, In(Passo, "balanco_1", Duty.Drink)),
                From(22.5f, In(Passo, "cama_1", Duty.Sleep))
            }),
            new VillagerDefinition("zulmira", "Zulmira", "cozinheira da Taberna do Passo", "cida", 0.20f, new[] { 0.74f, 0.47f, 0.15f }, 1.05f, 1.20f, In(Passo, "fogo", Duty.Stir), new[]
            {
                From(5.5f, In(Passo, "fogo", Duty.Stir)),
                From(9f, In(Passo, "vassoura_1", Duty.Sweep), In(Passo, "vassoura_2", Duty.Sweep)),
                From(11f, In(Passo, "fogo", Duty.Stir)),
                From(14.5f, In(Passo, "balcao", Duty.Stand)),
                From(16.5f, In(Passo, "fogo", Duty.Stir)),
                From(21f, In(Passo, "cama_2", Duty.Sleep))
            }),

            // ------------------------------------------------------------ the boatmen above the pier
            new VillagerDefinition("raimundo", "Mestre Raimundo", "barqueiro", "raimundo", 0.10f, null, 0.78f, 1.10f, In(Barcos, "varanda", Duty.Sit), new[]
            {
                From(6f, In(Barcos, "mesa_1", Duty.Drink)),
                From(7.5f, Pier(-3.5f, -4.0f, 215f, Duty.Stand), Pier(-5.4f, -3.4f, 150f, Duty.Stand)),
                From(12f, In(Barcos, "varanda", Duty.Sit)),
                From(14f, Pier(0f, 5.2f, 0f, Duty.Stand)),
                From(17.5f, In(Barcos, "varanda", Duty.Sit)),
                From(19.5f, In(Barcos, "balanco", Duty.Drink)),
                From(21.5f, In(Barcos, "cama_dono", Duty.Sleep))
            }),
            new VillagerDefinition("benedita", "Benedita", "redeira", "cida", 0f, new[] { 0.36f, 0.26f, 0.56f }, 0.96f, 1.20f, In(Barcos, "cadeira", Duty.Sit), new[]
            {
                From(6f, In(Barcos, "fogao", Duty.Stir)),
                From(8.5f, In(Barcos, "banco", Duty.Sit)),
                From(11f, In(Barcos, "fogao", Duty.Stir)),
                From(13f, In(Barcos, "vassoura_1", Duty.Sweep), In(Barcos, "terreiro", Duty.Sweep)),
                From(15.5f, Pier(0.35f, 3.4f, 180f, Duty.Stand)),
                From(18f, In(Barcos, "fogao", Duty.Stir)),
                From(21f, In(Barcos, "cama_1", Duty.Sleep))
            }),

            // ------------------------------------------------------------ the farm of the southeast
            new VillagerDefinition("halina", "Halina", "dona da fazenda", "halina", 0.30f, null, 1.20f, 1.40f, In(Fazenda, "mesa_1", Duty.Sit), new[]
            {
                From(5.5f, In(Fazenda, "fogao", Duty.Stir)),
                From(7f, In(Paiol, "ferramentas", Duty.Stand)),
                From(8.5f, Tree(790f, 262f, 0), Tree(790f, 262f, 1), Tree(790f, 262f, 2)),
                From(12.5f, In(Fazenda, "varanda", Duty.Drink)),
                From(14.5f, In(Paiol, "palha", Duty.Weed)),
                From(17f, In(Fazenda, "fogao", Duty.Stir)),
                From(19.5f, In(Fazenda, "balanco", Duty.Sit)),
                From(21.5f, In(Fazenda, "cama_dono", Duty.Sleep))
            }),
            new VillagerDefinition("firmino", "Firmino", "peão da fazenda", "tiao", -0.10f, new[] { 0.30f, 0.42f, 0.16f }, 0.88f, 1.30f, In(Fazenda, "cadeira", Duty.Sit), new[]
            {
                From(6f, In(Fazenda, "mesa_2", Duty.Drink)),
                From(7f, Harvest(-3.0f, -2.0f, 250f, Duty.Weed), Harvest(3.4f, 0.8f, 40f, Duty.Stand)),
                From(12.5f, In(Fazenda, "banco", Duty.Drink)),
                From(14f, Tree(806f, 214f, 0), Tree(806f, 214f, 1), Tree(806f, 214f, 2)),
                From(17.5f, In(Paiol, "terreiro", Duty.Sweep)),
                From(19f, In(Fazenda, "mesa_1", Duty.Drink)),
                From(21f, In(Fazenda, "cama_1", Duty.Sleep))
            }),

            // ------------------------------------------------------------ the camp of the first fire
            new VillagerDefinition("matinta", "Matinta", "feiticeira das poções", "matinta", 0.05f, null, 1.10f, 1.15f, Roofed(Encampment.Witch, 0f, -0.76f, 0f, Duty.Brew), new[]
            {
                // She keeps the hours of the owl.
                From(1.5f, Bed(Encampment.Witch, 2.02f, -0.28f, 176f, 0.12f, 0.36f, 0.16f, 0.55f)),
                From(7.5f, Roofed(Encampment.Witch, 0f, -0.76f, 0f, Duty.Brew)),
                From(12f, Roofed(Encampment.Witch, -0.45f, -1.95f, 176f, Duty.Stand)),
                From(12.8f, Roofed(Encampment.Witch, 0f, -0.76f, 0f, Duty.Brew))
            }),
            new VillagerDefinition("justino", "Pai Justino", "guardião das histórias", "justino", 0.35f, null, 0.74f, 0.80f, Roofed(Encampment.Family, -0.34f, -0.30f, 90f, Duty.Smoke, 0.45f), new[]
            {
                From(5.5f, Camp(Encampment.Stump, 0f, 0.03f, 0f, Duty.Smoke, 0.45f)),
                From(21.5f, Bed(Encampment.Family, -0.80f, -0.42f, 0f, 0.14f, 0.86f, 0.84f, 0.78f))
            }),
            new VillagerDefinition("carmem", "Carmem", "negociante de preciosidades", "carmem", 0.55f, null, 1.16f, 1.25f, Roofed(Encampment.Solo, 0.04f, -0.25f, 90f, Duty.Fan, 0.45f), new[]
            {
                From(8f, Camp(Encampment.Wagon, -0.72f, 2.14f, 10f, Duty.Fan), Camp(Encampment.Wagon, 0.30f, 1.95f, -8f, Duty.Fan)),
                From(23f, Bed(Encampment.Solo, -0.42f, -0.42f, 0f, 0.14f, 0.52f, 0.08f, 0.12f))
            }),
            new VillagerDefinition("jorge", "Jorge", "ferreiro e guerreiro", "jorge", -0.35f, null, 0.70f, 1.40f, Roofed(Encampment.Forge, 0.30f, 0.48f, 0f, Duty.Smith), new[]
            {
                From(6.5f, Roofed(Encampment.Forge, 0.30f, 0.48f, 0f, Duty.Smith)),
                From(12f, Camp(Encampment.Forge, 1.30f, 2.95f, 6f, Duty.Stand)),
                From(13f, Roofed(Encampment.Forge, 0.30f, 0.48f, 0f, Duty.Smith)),
                From(19f, Camp(Encampment.Forge, 1.30f, 2.95f, 6f, Duty.Stand)),
                From(20.5f, Upon(Duty.Muse, Encampment.Forge, 1.66f, -1.66f, 90f, 0.10f, 0.24f, 0.44f, 0.62f)),
                From(23f, Bed(Encampment.Forge, 1.66f, -1.66f, 90f, 0.10f, 0.24f, 0.44f, 0.62f))
            }, nook: Roofed(Encampment.Forge, 2.17f, -0.74f, -90f, Duty.Stand)),
            new VillagerDefinition("cosme", "Cosme", "o menino das frutas", "cosme", 0.95f, null, 1.60f, 1.05f, Roofed(Encampment.Family, 0.34f, -0.30f, -90f, Duty.Lick, 0.45f), new[]
            {
                From(7f, Camp(Encampment.Fruit, 1.55f, 0.35f, -6f, Duty.Lick), Camp(Encampment.Fruit, 0.05f, 1.35f, 8f, Duty.Lick)),
                From(17.5f, Camp(Encampment.Stump, -0.95f, 1.05f, 135f, Duty.Lick)),
                From(20f, Upon(Duty.Cross, Encampment.Family, 0.80f, -0.42f, 0f, 0.14f, 0.86f, 0.26f, 0.16f)),
                From(22f, Bed(Encampment.Family, 0.80f, -0.42f, 0f, 0.14f, 0.86f, 0.26f, 0.16f))
            }, nook: Roofed(Encampment.Family, 0.30f, 1.08f, 0f, Duty.Stand)),

            new VillagerDefinition("chiquinha", "Chiquinha", "trançadeira", "chiquinha", 0.70f, null, 1.02f, 1.20f, Roofed(Encampment.Braider, Encampment.Braiding.right, Encampment.Braiding.front, Encampment.BraidTurn, Duty.Braid), new[]
            {
                From(6f, Camp(Encampment.Braider, -0.45f, 2.05f, 14f, Duty.Stand)),
                From(7.2f, Roofed(Encampment.Braider, Encampment.Braiding.right, Encampment.Braiding.front, Encampment.BraidTurn, Duty.Braid)),
                From(12f, Roofed(Encampment.Braider, Encampment.BraidStool.right, Encampment.BraidStool.front, 0f, Duty.Drink, 0.48f)),
                From(13f, Roofed(Encampment.Braider, Encampment.Braiding.right, Encampment.Braiding.front, Encampment.BraidTurn, Duty.Braid)),
                // The story of the evening is told by the fire, and she listens to it on her feet.
                From(18.2f, Camp(Encampment.Stump, 1.15f, 1.30f, 216f, Duty.Stand)),
                From(20f, Roofed(Encampment.Braider, Encampment.BraidStool.right, Encampment.BraidStool.front, 0f, Duty.Drink, 0.48f)),
                From(21.8f, Bed(Encampment.Braider, -0.76f, -0.22f, 0f, 0.14f, 0.86f, 0.60f, 0.18f))
            }),

            // ------------------------------------------------------------ the pasture beside the tent of the hero
            new VillagerDefinition("rosalino", "Rosalino", "boiadeiro", "boiadeiro", 0.40f, null, 0.84f, 1.10f, Roofed(Corral.FromFire(Corral.Tent), 0.04f, -0.25f, 90f, Duty.Drink, 0.45f), new[]
            {
                From(5.5f, Yard(-2.75f, 8.25f, -86f, Duty.Stand)),
                From(8f, Yard(2.55f, 7.05f, 196f, Duty.Stand), Yard(-2.75f, 8.25f, -86f, Duty.Stand), Yard(-3.4f, 6.75f, 172f, Duty.Stand)),
                From(12f, Yard(Corral.Bench.x, Corral.Bench.z, Corral.Bench.yaw, Duty.Drink, Bench)),
                From(13.5f, Yard(-3.4f, 6.75f, 172f, Duty.Stand), Yard(2.55f, 7.05f, 196f, Duty.Stand), Yard(-2.75f, 8.25f, -86f, Duty.Stand)),
                From(18f, Yard(Corral.Bench.x, Corral.Bench.z, Corral.Bench.yaw, Duty.Drink, Bench)),
                From(21f, Bed(Corral.FromFire(Corral.Tent), -0.42f, -0.42f, 0f, 0.14f, 0.24f, 0.40f, 0.36f))
            })
        };

        public static VillagerDefinition Find(string id)
        {
            foreach (var v in All) if (v.Id == id) return v;
            return null;
        }
    }
}
