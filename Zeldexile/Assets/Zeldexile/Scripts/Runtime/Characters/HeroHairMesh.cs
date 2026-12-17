using System.Collections.Generic;
using UnityEngine;

namespace Zeldexile.Characters
{
    // Long sweeps follow the part of the imported hair. Shorter, finer locks
    // break its silhouette. Baked into the existing skin before motion shapes
    // are fitted, so a turn or gust always carries the tips with their roots.
    internal static class HeroHairMesh
    {
        internal static void Comb(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uv,
            List<Vector4> tangents, List<Color> colors, List<BoneWeight> bones, List<int> indices,
            Vector3 origin, float mm)
        {
            int crown = 0;
            float part = 0;
            for (int i = 0; i < vertices.Count; ++i)
            {
                if (vertices[i].y > vertices[crown].y) crown = i;
                var p = (vertices[i] - origin) * mm;
                if (p.y > 1493f && p.y < 1501f && p.z > 57f && Mathf.Abs(p.x) < 20f)
                    part += p.x;
            }
            if (part == 0f) return;
            float flip = -Mathf.Sign(part);
            var head = bones[crown];
            Soften(vertices, normals, indices, origin, mm, flip);
            int section = 0;
            void Sweep(float width, Vector3 outside, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                // Parallel transport prevents a twisting tip on a hook-shaped lock.
                outside.x *= flip;
                a.x *= flip; b.x *= flip; c.x *= flip; d.x *= flip;
                int start = vertices.Count;
                int steps = width >= 6f ? 14 : 11;
                int sides = width >= 6f ? 10 : 6;
                var across = Vector3.Cross(outside, b-a).normalized;
                var weight = new BoneWeight { boneIndex0 = head.boneIndex0, weight0 = 1f };
                void Add(Vector3 p, Vector3 normal, Vector3 tangent, float u, float t)
                {
                    vertices.Add(origin + p/mm);
                    normals.Add(normal);
                    // The negative U range selects the drawn hair in the hero shader.
                    // U runs across the lock, V along it. Even offsets identify locks.
                    uv.Add(new Vector2(u-6f, t+2f*section));
                    if (colors.Count > 0) colors.Add(Color.white);
                    if (tangents.Count > 0) tangents.Add(new Vector4(tangent.x,tangent.y,tangent.z,1f));
                    bones.Add(weight);
                }

                for (int i = 0; i < steps; ++i)
                {
                    float t = (float)i/steps, s = 1f-t;
                    var center = a*(s*s*s) + 3f*s*t*(b*s+c*t) + d*(t*t*t);
                    var velocity = 3f*(s*s*(b-a) + 2f*s*t*(c-b) + t*t*(d-c));
                    var direction = velocity.normalized;
                    across = Vector3.ProjectOnPlane(across, direction).normalized;
                    var normal = Vector3.Cross(direction, across);
                    float radius = width*s*(0.05f + 3.63f*t);
                    float slope = width*(3.58f-7.26f*t)/velocity.magnitude;
                    for (int j = 0; j < sides; ++j)
                    {
                        float angle = 2f*Mathf.PI*j/sides;
                        float u = Mathf.Cos(angle), v = Mathf.Sin(angle);
                        var p = center + radius*(u*across + 0.46f*v*normal);
                        var n = (u*across + (v/0.46f)*normal - slope*direction).normalized;
                        var crownNormal = (p - new Vector3(0,1528,-33)).normalized;
                        n = Vector3.Lerp(n,crownNormal,0.82f*s*s).normalized;
                        Add(p, n, Vector3.ProjectOnPlane(direction, n).normalized, u, t);
                        int k = start + i*sides + j, next = start + i*sides + (j+1)%sides;
                        indices.Add(k);
                        indices.Add(next);
                        if (i == steps - 1) indices.Add(start + steps*sides);
                        else
                        {
                            indices.Add(k+sides);
                            indices.Add(k+sides);
                            indices.Add(next);
                            indices.Add(next+sides);
                        }
                    }
                }
                Add(d,(d-c).normalized,across,0f,1f);
                section++;
            }

            var front = Vector3.forward;
            var top = Vector3.up;
            var back = Vector3.back;
            var left = Vector3.left;
            var right = Vector3.right;

            // Part and bangs. Keep a window over each moving brow.
            Sweep(12, front, new(-4,1570,51),new(-14,1545,85),new(-4,1513,72),new(-8,1489,57));
            Sweep(6, front, new(1,1567,53),new(-8,1542,84),new(11,1523,77),new(19,1500,48));
            Sweep(3, front, new(-10,1558,66),new(-1,1543,87),new(-2,1511,68),new(-1,1499,62));
            Sweep(10, front, new(-10,1564,55),new(-38,1552,79),new(-19,1524,80),new(-38,1501,58));
            Sweep(5, front, new(-17,1555,60),new(-21,1537,77),new(-15,1510,72),new(-30,1495,57));
            Sweep(13, front, new(-13,1560,54),new(-49,1554,74),new(-45,1506,59),new(-73,1497,44));
            Sweep(5, front, new(-41,1540,50),new(-58,1508,58),new(-57,1497,55),new(-88,1491,37));
            Sweep(13, front, new(1,1560,48),new(45,1569,67),new(61,1511,44),new(55,1469,20));
            Sweep(4, front, new(26,1552,48),new(49,1533,68),new(58,1493,39),new(60,1475,20));
            Sweep(9, front, new(10,1566,43),new(43,1575,49),new(42,1527,70),new(76,1518,38));
            Sweep(4, front, new(43,1555,43),new(53,1539,53),new(70,1511,48),new(83,1518,27));
            Sweep(7, right, new(50,1539,18),new(75,1511,38),new(66,1478,23),new(57,1458,12));
            Sweep(5, left, new(-63,1527,13),new(-74,1506,38),new(-67,1471,25),new(-49,1456,14));

            // Fine ends cross the broad strokes near the part.
            Sweep(3, front, new(18,1554,49),new(17,1530,75),new(33,1522,63),new(27,1505,48));
            Sweep(2, front, new(46,1532,49),new(58,1507,52),new(62,1482,26),new(55,1462,25));
            Sweep(3, front, new(-55,1549,40),new(-84,1519,55),new(-75,1518,46),new(-106,1504,27));
            Sweep(6, front, new(-3,1558,52),new(-34,1590,72),new(-44,1556,55),new(-75,1542,30));
            Sweep(12, front, new(-4,1565,48),new(-31,1594,65),new(-73,1564,42),new(-103,1540,12));
            Sweep(6, front, new(-3,1568,40),new(-37,1608,52),new(-66,1572,33),new(-97,1568,5));
            Sweep(8, front, new(6,1563,44),new(28,1595,53),new(71,1563,42),new(78,1540,25));

            // A lifted cowlick, a small secondary curl and longer sweeps over the crown.
            Sweep(8, front, new(0,1580,-4),new(5,1614,16),new(36,1634,-8),new(6,1640,-6));
            Sweep(3, front, new(-8,1593,4),new(-15,1621,21),new(-5,1630,11),new(5,1631,5));
            Sweep(4, left, new(-24,1593,-14),new(-39,1619,-12),new(-31,1621,-41),new(-24,1612,-65));
            Sweep(13, top, new(-9,1590,22),new(-32,1619,7),new(-58,1609,1),new(-86,1585,-16));
            Sweep(7, top, new(-15,1597,-8),new(-52,1619,-34),new(-71,1598,-56),new(-91,1581,-74));
            Sweep(11, top, new(0,1599,-18),new(13,1623,-36),new(26,1612,-75),new(17,1590,-101));
            Sweep(7, top, new(17,1592,-23),new(50,1619,-34),new(56,1596,-74),new(64,1576,-100));

            Sweep(7, top, new(-18,1591,-13),new(-46,1622,-12),new(-62,1600,-23),new(-83,1591,-40));
            Sweep(5, top, new(9,1597,-4),new(37,1625,-8),new(56,1597,-17),new(69,1596,-48));
            Sweep(3, top, new(-25,1591,3),new(-58,1632,-25),new(-64,1579,-28),new(-89,1585,-56));

            // The heavy side of the part arcs back past the ear.
            Sweep(15, left, new(-14,1575,28),new(-76,1591,59),new(-90,1541,0),new(-134,1554,-26));
            Sweep(8, left, new(-33,1584,8),new(-95,1583,26),new(-100,1542,-9),new(-137,1544,-33));
            Sweep(4, top, new(-63,1562,11),new(-108,1565,7),new(-105,1551,-12),new(-140,1558,-21));
            Sweep(13, left, new(-54,1557,31),new(-93,1546,55),new(-92,1491,13),new(-119,1506,-6));
            Sweep(6, left, new(-86,1553,20),new(-98,1536,27),new(-108,1515,19),new(-127,1518,-4));
            Sweep(10, left, new(-64,1530,32),new(-80,1510,45),new(-91,1489,32),new(-99,1491,17));
            Sweep(7, left, new(-77,1526,13),new(-76,1509,28),new(-88,1479,21),new(-84,1465,6));
            Sweep(12, left, new(-82,1542,-31),new(-101,1510,-10),new(-82,1478,-30),new(-112,1461,-54));
            Sweep(5, left, new(-87,1513,-37),new(-94,1495,-12),new(-90,1460,-38),new(-91,1464,-49));
            Sweep(13, left, new(-32,1596,-22),new(-94,1599,-32),new(-94,1546,-70),new(-107,1557,-95));
            Sweep(9, left, new(-59,1582,-44),new(-119,1542,-60),new(-97,1526,-85),new(-102,1494,-110));

            Sweep(10, left, new(-59,1564,-40),new(-111,1543,-32),new(-99,1503,-48),new(-111,1489,-71));
            Sweep(4, left, new(-82,1555,-17),new(-119,1544,-19),new(-111,1513,-56),new(-124,1502,-73));
            Sweep(13, left, new(-24,1590,-15),new(-99,1610,-17),new(-103,1545,-45),new(-118,1542,-74));
            Sweep(9, left, new(-46,1584,-15),new(-110,1564,-13),new(-102,1539,-75),new(-118,1523,-75));
            Sweep(6, left, new(-71,1522,-31),new(-108,1516,-20),new(-106,1479,-62),new(-104,1469,-70));
            Sweep(3, left, new(-82,1580,-28),new(-105,1579,-26),new(-106,1558,-53),new(-123,1557,-73));

            // Quieter side, with a curl at the temple.
            Sweep(14, right, new(11,1580,24),new(73,1591,53),new(67,1526,19),new(103,1530,-7));
            Sweep(5, right, new(56,1553,32),new(84,1540,40),new(79,1518,17),new(103,1517,5));
            Sweep(8, right, new(46,1541,32),new(69,1515,48),new(77,1498,29),new(88,1486,4));
            Sweep(13, right, new(27,1592,-14),new(89,1597,16),new(89,1535,-31),new(112,1548,-50));
            Sweep(7, right, new(68,1577,-23),new(87,1552,-17),new(98,1534,-22),new(107,1534,-38));
            Sweep(11, right, new(69,1552,-15),new(101,1516,16),new(70,1496,-15),new(80,1476,-15));
            Sweep(6, right, new(75,1547,-10),new(98,1528,-4),new(88,1506,-24),new(96,1491,-36));
            Sweep(12, right, new(40,1581,-32),new(103,1553,-48),new(86,1518,-71),new(111,1527,-95));
            Sweep(6, right, new(42,1571,-43),new(109,1526,-56),new(92,1515,-76),new(102,1511,-85));

            Sweep(11, right, new(40,1588,7),new(87,1605,-22),new(76,1550,-65),new(101,1561,-90));
            Sweep(4, right, new(43,1581,12),new(83,1601,-34),new(79,1577,-63),new(91,1575,-79));
            Sweep(8, right, new(70,1548,-32),new(103,1529,-26),new(88,1493,-53),new(102,1479,-63));
            Sweep(3, right, new(68,1508,7),new(90,1502,3),new(83,1481,0),new(89,1476,-7));

            // Short, overlapping ends along the nape. Stagger both sides.
            for (int s = -1; s <= 1; s += 2)
            {
                float h = 7f*s;
                Sweep(12, s*right, new(57*s,1555,-42),new(107*s,1517,-48),new(77*s,1470+h,-60),new(85*s,1460+h,-85));
                Sweep(6, s*right, new(58*s,1532,-61),new(89*s,1498,-56),new(77*s,1471,-51),new(73*s,1450-h,-53));
                Sweep(10, s*right, new(55*s,1543,-71),new(84*s,1508,-67),new(67*s,1457,-82),new(63*s,1446-h,-103));
                Sweep(5, s*right, new(51*s,1534,-56),new(75*s,1493,-46),new(62*s,1462,-64),new(58*s,1431-h,-74));
                Sweep(4, s*right, new(57*s,1516,-79),new(95*s,1485,-102),new(50*s,1454,-102),new(60*s,1446+h,-118));
                Sweep(7, s*right, new(52*s,1500,-44),new(68*s,1471,-52),new(51*s,1445,-52),new(52*s,1433,-81));
                Sweep(3, s*right, new(54*s,1485,-52),new(67*s,1455,-48),new(55*s,1448,-64),new(61*s,1434,-78));
                Sweep(13, back, new(37*s,1581,-76),new(74*s,1562,-115),new(55*s,1510,-118),new(86*s,1495+h,-128));
                Sweep(5, back, new(48*s,1541,-97),new(74*s,1516,-104),new(58*s,1490,-101),new(71*s,1467-h,-119));
                Sweep(12, back, new(37*s,1525,-100),new(74*s,1509,-128),new(41*s,1461,-125),new(49*s,1443+h,-113));
                Sweep(6, back, new(31*s,1501,-116),new(52*s,1470,-138),new(41*s,1452,-117),new(31*s,1440+h,-108));
                Sweep(10, back, new(18*s,1587,-95),new(39*s,1546,-150),new(26*s,1516,-127),new(47*s,1495-h,-148));
                Sweep(13, back, new(9*s,1530,-116),new(39*s,1497,-151),new(20*s,1459,-133),new(24*s,1456+h,-137));
            }
            Sweep(10, back, new(7,1578,-93),new(-7,1548,-145),new(17,1522,-146),new(6,1496,-149));
            Sweep(7, back, new(-6,1509,-118),new(-15,1489,-148),new(9,1455,-124),new(-9,1449,-129));
        }

        // Average adjacent positions across UV seams. Preserve the forehead,
        // ears, cheek and neck. Only the rough outer shell needs rounding.
        private static void Soften(List<Vector3> vertices, List<Vector3> normals, List<int> indices,
            Vector3 origin, float mm, float flip)
        {
            var aliases = new Dictionary<Vector3, int>();
            var group = new int[vertices.Count];
            var amount = new float[group.Length];
            int size = 0;
            for (int i = 0; i < group.Length; i++)
            {
                var p = (vertices[i]-origin)*mm;
                if (p.y < 1438f) continue;
                float fringe = Mathf.SmoothStep(0,1,Mathf.InverseLerp(52,60,p.z+0.0046f*p.x*p.x));
                float hair = Mathf.Max(Mathf.InverseLerp(1502,1522,p.y), Mathf.InverseLerp(73,88,Mathf.Abs(p.x)));
                hair = Mathf.Max(hair,Mathf.InverseLerp(52,86,-p.z));
                hair = Mathf.Max(hair,fringe*Mathf.InverseLerp(1489,1498,p.y));
                if (hair <= 0) continue;
                if (!aliases.TryGetValue(vertices[i], out int id)) aliases.Add(vertices[i],id = ++size);
                group[i] = id;
                amount[i] = hair*Mathf.InverseLerp(1438,1458,p.y);
            }

            // Fold the blunt spikes of the source below the new sweeps.
            // Keep the outer corner of the eye visible from the quiet side.
            for (int i = 0; i < group.Length; i++)
            {
                var p = (vertices[i]-origin)*mm;
                p.x *= flip;
                float crest = Mathf.SmoothStep(1,0,Vector3.Distance(p,new Vector3(-50,1628,-22))/31f);
                float centre = Mathf.SmoothStep(1,0,Vector3.Distance(p,new Vector3(-2,1631,3))/20f);
                float spike = Mathf.SmoothStep(1,0,Vector3.Distance(p,new Vector3(-90,1594,-28))/26f);
                float tuft = Mathf.SmoothStep(1,0,Vector3.Distance(p,new Vector3(-126,1545,-28))/38f);
                float bang = Mathf.SmoothStep(1,0,Vector3.Distance(p,new Vector3(51,1477,34))/23f);
                bang *= Mathf.InverseLerp(26,32,p.z) * Mathf.InverseLerp(46,50,p.x)
                     * Mathf.InverseLerp(1492,1481,p.y);
                vertices[i] += new Vector3((9f*spike+19f*tuft+5f*bang)*flip,
                    -9f*spike+3f*bang-17f*crest-9f*centre, -5f*bang)/mm;
            }

            var positions = new Vector3[size+1];
            var shading = new Vector3[size+1];
            var degree = new int[size+1];
            for (int pass = 0; pass < 5; ++pass)
            {
                System.Array.Clear(positions,0,positions.Length);
                System.Array.Clear(shading,0,shading.Length);
                System.Array.Clear(degree,0,degree.Length);
                for (int i = 0; i < indices.Count; i+=3)
                for (int j = 0; j < 3; ++j)
                {
                    int id = group[indices[i+j]];
                    if (id == 0) continue;
                    int a = indices[i+(j+1)%3], b = indices[i+(j+2)%3];
                    positions[id] += vertices[a]+vertices[b];
                    shading[id] += normals[a]+normals[b];
                    degree[id] += 2;
                }
                for (int i = 0; i < group.Length; ++i)
                {
                    int id = group[i];
                    if (degree[id] == 0) continue;
                    vertices[i] = Vector3.Lerp(vertices[i],positions[id]/degree[id],0.56f*amount[i]);
                    normals[i] = Vector3.Lerp(normals[i],shading[id].normalized,0.48f*amount[i]).normalized;
                }
            }
        }
    }
}
