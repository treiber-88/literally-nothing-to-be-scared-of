using System.Collections.Generic;
using Godot;

namespace Nothing;

/// <summary>
/// The hand-designed floor plans: two levels, one above the other, joined by two staircases.
/// The building has edges now. It only feels as though it does not.
///
///   #  solid concrete           .  hallway
///   D  doorway (a short passage with a steel door across it)
///   c  jail cell (barred on the side that faces a hallway)
///   v  stairs going down (always two cells, descending toward the east)
///   ^  the same two cells seen from the level below
///   The floor plans are two levels, then a third, smaller one under them, reached past the lasers.
///   other letters: rooms. Touching cells with the same letter form one room.
/// </summary>
public static class Map
{
    public const float Cell = 3f;
    /// <summary>Metres from one floor to the floor below: 3 m of room and 1 m of slab.</summary>
    public const float Drop = 4f;

    static readonly string[] Level9 =
    {
        //         1111111111222222222233
        //1234567890123456789012345678901
        "################################", //  0
        "#..............................#", //  1  ring corridor
        "#.ccccccccc.#D###D##.####D####.#", //  2  north cells / stores, infirmary / mess
        "#.#RRR#OOO#.SSS#IIII.#MMMMMMM#.#", //  3  office, warden
        "#.DRRR#OOOD.SSS#IIII.DMMMMMMM#.#", //  4
        "#.#RRR#OOO#.SSS#IIII.#MMMMMMM#.#", //  5
        "#.ccccccccc.#####D##.#########.#", //  6  the cell you wake up in is in this row
        "#..............................#", //  7  the long hall
        "#.ccccccccc.########.##D######.#", //  8
        "#.#NNN#NNN#.###AAAA#.#WWWW#TT#.#", //  9  interview rooms / armoury / barracks, duty room
        "#.DNNN#NNND.vv#AAAAD.#WWWW#TTD.#", // 10  west stair
        "#.#NNN#NNN#.###AAAA#.#WWWW#TT#.#", // 11
        "#.ccccccccc.########.#########.#", // 12
        "#..............................#", // 13
        "#.####D####.cccccccc.#########.#", // 14
        "###LLLLLLL#.########.####XXXXX##", // 15  records room / stores
        "###LLLLLLL#.DVVV#UUD.vv##XXXXX##", // 16  east stair
        "###LLLLLLL#.########.####XXXXX##", // 17
        "#.#########.cccccccc.######D##.#", // 18
        "#..............................#", // 19
        "#.##D###D##.cccccccc.###D#####.#", // 20
        "#.#YYY#QQQ#.########.#EEEEEEE#.#", // 21  the collapsed room, visiting room / evidence
        "#.#YYY#QQQ#.De######.#EEEEEEE#.#", // 22
        "#.#########.cccccccc.#########.#", // 23
        "#..............................#", // 24
        "################################", // 25
    };

    static readonly string[] Level10 =
    {
        "################################", //  0
        "######RRRR##########UUUU########", //  1
        "########D#############D#########", //  2
        "###..........................###", //  3
        "###.cccccccccc.########.####.###", //  4  the old cells
        "###.##########.#BBBBBB#.c##c.###", //  5  boiler room
        "###.#KKKKKK###.#BBBBBB#.c##c.#S#", //  6  kennels
        "###.DKKKKKK###.DBBBBBB#.c##c.DS#", //  7
        "###.#KKKKKK###.#BBBBBB#.c##c.#S#", //  8
        "###.##########.####D###.c##c.###", //  9
        "###.########^^.#PPPPPP#.c##c.###", // 10  foot of the west stair / pump room
        "###.cccccc####.####D###.####.###", // 11
        "###..........................De#", // 12
        "#######D######.########.####.###", // 13
        "#####GGGGGG#S#.#YYYY###.#ZZ#.###", // 14  morgue / collapsed / the keeper's room
        "#####GGGGGG#SD.DYYYY###.DZZ#.###", // 15
        "#W#.#GGGGGG#S#.#YYYY#^^.#ZZ#.###", // 16  foot of the east stair
        "#WD.##########.########.####.###", // 17
        "#W#.#HHHHHHHH#.########.c##c.###", // 18  the archive
        "###.#HHHHHHHHD.#FFFFFF#.c##c.###", // 19  flooded stores
        "###.#HHHHHHHH#.#FFFFFFD.c##c.###", // 20
        "###.##########.########.####.###", // 21
        "###..........................###", // 22
        "############D#######.###########", // 23
        "##########EEEEE#####.vv#########", // 24  the stair down to -11, behind the lasers
        "################################", // 25
    };

    static readonly string[] Level11 =
    {
        "################################", //  0
        "################################", //  1
        "################################", //  2
        "#############KKKKKK#############", //  3  kennels
        "#############KKKKKK#############", //  4
        "###############D######GGGG######", //  5
        "##########...........DGGGG######", //  6  the upper hall / morgue
        "##########.###########GGGG######", //  7
        "##########.#NNN#################", //  8
        "##########.DNNN########HHHH#####", //  9  interview room / archive
        "##########.#NNN########HHHHD.###", // 10
        "##########.############HHHH#.###", // 11
        "##########.#################.###", // 12
        "##########.#cccccccc########.###", // 13  cells
        "##########...................De#", // 14  the long hall
        "##########.#########cccccc##.###", // 15  cells
        "##########.vv###############.###", // 16  the stair down to the gallery of -12
        "####################BBBBBBB#.###", // 17
        "####################BBBBBBB#.###", // 18
        "####################BBBBBBBD.###", // 19  generator hall
        "####################BBBBBBB#.###", // 20
        "####################BBBBBBB#.###", // 21
        "############################.###", // 22
        "############################.###", // 23
        "#####################^^......###", // 24  foot of the stair from -10
        "################################", // 25
    };

    /// <summary>The gallery round the cistern: J is the walkway, j the open air over the pit.</summary>
    static readonly string[] Level12a =
    {
        "################################", //  0
        "################################", //  1
        "################################", //  2
        "################################", //  3
        "################################", //  4
        "################################", //  5
        "################################", //  6
        "################################", //  7
        "################################", //  8
        "################################", //  9
        "################################", // 10
        "################################", // 11
        "################################", // 12
        "#############c.c#JJJJJJJ########", // 13
        "#############c.c#JjjjjjJ########", // 14
        "##############.##JjjjjjJ########", // 15
        "###########^^...DJjjjjjJ########", // 16  foot of the stair from -11
        "#################JjjjjjJ########", // 17
        "#################JjjjjjJ########", // 18
        "#################JJJJJJJ########", // 19
        "################################", // 20
        "################################", // 21
        "################################", // 22
        "################################", // 23
        "################################", // 24
        "################################", // 25
    };

    /// <summary>Level -12 proper. o is the floor of the cistern, open to the gallery above it.</summary>
    static readonly string[] Level12 =
    {
        "################################", //  0
        "################################", //  1
        "##............................##", //  2
        "##.###D####D##.##########.###.##", //  3
        "##.#AAAAA#MMM#.#EEEEEEEE#.#TT.##", //  4  armoury, magazine / evidence / duty room
        "##.#AAAAA#MMM#.#EEEEEEEE#.DTT.##", //  5
        "##.#AAAAA#MMM#.DEEEEEEEE#.#TT.##", //  6
        "##.###########.#EEEEEEEED.###.##", //  7
        "##.vv#########.#EEEEEEEE#.###.##", //  8  the stair down to the laboratory
        "##.###########.#EEEEEEEE#.#KK.##", //  9  kennels
        "##.#ccccccccc#.##########.#KK.##", // 10
        "##........................DKK.##", // 11
        "##.#ccccccccc#.##########.#KK.##", // 12
        "##.###########.De########.#KK.##", // 13
        "##.###########.###ooooo##.###.##", // 14  the cistern
        "##.#XXXXXX####.###ooooo##.###.##", // 15  stores
        "##.#XXXXXX####.###oooooD..###.##", // 16  the door at the bottom
        "##.DXXXXXX####.###ooooo##.###.##", // 17
        "##.#XXXXXX####.###ooooo##.#SS.##", // 18
        "##.#XXXXXX####.##########.DSS.##", // 19
        "##.#######WWW#.#cccccccc#.#SS.##", // 20  barracks
        "##.#######WWW#............#SS.##", // 21
        "##.########D##.#cccccccc#.###.##", // 22
        "##............................##", // 23
        "################################", // 24
        "################################", // 25
    };

    /// <summary>The laboratory, and the little that can be reached of what is under it.</summary>
    static readonly string[] Level13 =
    {
        "################################", //  0
        "################################", //  1
        "################################", //  2
        "#########............###########", //  3
        "#########.##########.#LLLLL#####", //  4
        "#########.#RRRRRRRR#.#LLLLL#####", //  5
        "#########.#RRRRRRRR#.#LLLLL#####", //  6
        "#########.####D#cccc.###D#######", //  7
        "###^^........................###", //  8
        "######D##.##########.#######.###", //  9
        "#####ZZZ#.#KKKKKKKK#.#IIIII#.###", // 10
        "#####ZZZ#.DKKKKKKKK#.DIIIII#.###", // 11
        "#####ZZZ#.#KKKKKKKK#.#IIIII#.###", // 12
        "#########.#KKKKKKKK#.#IIIII#.###", // 13
        "#####GGG#.##########.#######.###", // 14
        "#####GGGD.#KKKKKKKK#.#EEEEE#.###", // 15
        "#####GGG#.DKKKKKKKK#.DEEEEE#.###", // 16
        "#####GGG#.#KKKKKKKK#.#EEEEE#.###", // 17
        "#########.#KKKKKKKK#.#EEEEE#.###", // 18
        "#########.##########.#######.###", // 19
        "###eD........................###", // 20
        "########################D#######", // 21
        "########################.vv#####", // 22
        "################################", // 23
        "################################", // 24
        "################################", // 25
    };

    static readonly string[] Level14 =
    {
        "################################", //  0
        "################################", //  1
        "###################ccccc########", //  2
        "####.........................###", //  3
        "####.###########.###########.###", //  4
        "####.##IIIIIIII#.#AAAAAAAA##.###", //  5
        "####.##IIIIIIII#.#AAAAAAAA##.###", //  6
        "####.##IIIIIIII#.#AAAAAAAA##.###", //  7
        "####.##IIIIIIII#.#AAAAAAAA##.###", //  8
        "####.##IIIIIIII#.#AAAAAAAA##.###", //  9
        "####.##IIIIIIII#.#AAAAAAAA##.###", // 10
        "####.#####D#####.####D######.###", // 11
        "####.........................De#", // 12
        "########D###.####D#####D####.###", // 13
        "######PPPP##.##FFFFFF##yy###.###", // 14
        "######PPPP##.##FFFFFF##yy###.###", // 15
        "######PPPP##.##FFFFFF#######.###", // 16
        "######PPPP##.##FFFFFF#######.###", // 17
        "############.###############.###", // 18
        "############.###.###########.###", // 19
        "############........D.vv####.###", // 20
        "############################.###", // 21
        "#########################^^..###", // 22
        "################################", // 23
        "################################", // 24
        "################################", // 25
    };

    static readonly string[] Level15 =
    {
        "################################", //  0
        "################################", //  1
        "####eD....................######", //  2
        "######.########.#########.######", //  3
        "######.########D#########.######", //  4
        "######.##wwwwwwwwwwww####.######", //  5
        "######.##wwwwwwwwwwww####.######", //  6
        "######.##wwwwwwwwwwww####.######", //  7
        "#.......Dwwwwwwwwwwww####.######", //  8  the hall west of the white room
        "#.####.##wwwwwwwwwwww####.######", //  9
        "#.Dvv#.##wwwwwwwwwwww#gg#.#hh###", // 10  the door with no pad on it, and the stair to -16
        "#.####.###############ggD.Dhh###", // 11  the recess with the computer in it
        "######.##################.######", // 12
        "######.##ccccc###########.######", // 13
        "######...............####.######", // 14
        "##########D######D#######.######", // 15
        "#########SSSS##EEEEE#####.######", // 16
        "#########SSSS##EEEEE#####.######", // 17
        "#########SSSS##EEEEE#####.######", // 18
        "#########################.######", // 19
        "######################^^..######", // 20
        "################################", // 21
        "################################", // 22
        "################################", // 23
        "################################", // 24
        "################################", // 25
    };

    /// <summary>Level -16: two halls that cross, guns on most of the ceilings, a long room with a tripod in it, and behind that the slide. z is the room the slide leaves from: it has no floor of its own.</summary>
    static readonly string[] Level16 =
    {
        "################################", //  0
        "################################", //  1
        "##############..........De######", //  2  the north hall
        "#############c.###D####.########", //  3
        "#############c.#MMMMMM#.########", //  4  cells / the mess
        "########AAAAAc.#MMMMMM#.#qqqqqq#", //  5  armoury / the long room, with the tripod at the north end of it
        "########AAAAAc.#MMMMMM#.#qqqqqq#", //  6
        "########AAAAAc.#MMMMMM#.#qqqqqq#", //  7
        "########AAAAAc.#MMMMMM#.#qqqqqq#", //  8
        "##########D###.###D####.#qqqqqq#", //  9
        "###^^...................Dqqqqqq#", // 10  foot of the stair from -15; the first hall, crossed at x = 14
        "##########D###.###D####.#qqqqqq#", // 11
        "########SSSSSc.#BBBBBB#.#qqqqqq#", // 12  stores / boilers
        "########SSSSSc.#BBBBBB#.#qqqqqq#", // 13
        "########SSSSSc.#BBBBBB#.#qqqqqq#", // 14
        "########SSSSSc.#BBBBBB#.###D####", // 15  the door with the pad on it
        "#############c.#BBBBBB#.##zzz###", // 16  the room the slide goes down out of
        "#############c.###D####.##zzz###", // 17
        "##############..........##zzz###", // 18  the south hall
        "##################D#############", // 19
        "################KKKKKK##########", // 20  kennels
        "################KKKKKK##########", // 21
        "################KKKKKK##########", // 22
        "################################", // 23
        "################################", // 24
        "################################", // 25
    };

    /// <summary>Level -17: the foot of the slide (u: it has no ceiling, only the shaft), the main hall, and off it the computer room (m), the machines (s) and the elevator room (l). e is the car of the elevator, here and on every level.</summary>
        static readonly string[] Level17 =
    {
        "################################", //  0
        "################################", //  1
        "###bbbbbbbbb####################", //  2  the big room: the third tripod stands at the west end of it
        "###bbbbbbbbb####################", //  3
        "###bbbbbbbbbD......#############", //  4  the second hall, round a corner
        "###bbbbbbbbb######.#############", //  5
        "###bbbbbbbbb######.#############", //  6
        "#######D##########.#############", //  7
        "#######.##########D#############", //  8
        "#######.#######aaaaaaa##########", //  9  the guard room
        "#######.#######aaaaaaa##########", // 10
        "#######D#######aaaaaaa##########", // 11
        "#####kkkkk#####aaaaaaa##########", // 12  the last room before the elevator
        "#####kkkkk#######D##############", // 13
        "#######D#########.##############", // 14
        "#####e#.#########.##############", // 15  the elevator
        "#####D#D#########.########uuu###", // 16  the foot of the slide: open to the shaft above it
        "####llll###mmmmmm.#sssss##uuu###", // 17  the elevator room / the computer room / the hall north / the machines
        "####llll###mmmmmm.#sssss##uuu###", // 18
        "####llll###mmmmmm.#sssss###D####", // 19  the way on
        "####llll###mmmmmm.#sssss###.####", // 20
        "##############D##.###D#####.####", // 21
        "##########..................####", // 22  the main hall
        "################################", // 23
        "################################", // 24
        "################################", // 25
    };

    /// <summary>Level -18: the elevator, rooms, guns on the ceilings, and along the north side the long hall whose east end is the door to the stair. The beams in front of that door travel the hall and come back (see Lasers).</summary>
    static readonly string[] Level18 =
    {
        "################################", //  0
        "################################", //  1
        "##########AAAA####WWWWW#########", //  2  armoury / barracks
        "##########AAAA####WWWWW#########", //  3
        "##########AAAA####WWWWW#########", //  4
        "############D#######D###########", //  5
        "#####...................D.vv####", //  6  the long hall: the beams wait at its east end, in front of the door to the stair
        "########.######.################", //  7
        "########.#SSSS#.################", //  8
        "########.DSSSS#.#KKKKK##########", //  9  stores / kennels
        "########.#SSSS#.DKKKKK##########", // 10
        "########.######.#KKKKK##########", // 11
        "########........#KKKKK##########", // 12  the cross hall
        "########.###D##.################", // 13
        "########.#TTTT#.################", // 14  duty room
        "#####e##.#TTTT#.#BBBBB#XXXXX####", // 15  the elevator / boilers / stores
        "#####D##.######.DBBBBB#XXXXX####", // 16
        "#####...........#BBBBB#XXXXX####", // 17  the hall from the elevator
        "#####.#########.#BBBBB#XXXXX####", // 18
        "#####.#ccccccc#.#########D######", // 19  cells
        "#####.....................######", // 20  the south hall
        "##########D#####################", // 21
        "########MMMMMM##################", // 22  mess
        "########MMMMMM##################", // 23
        "################################", // 24
        "################################", // 25
    };

    /// <summary>Level -19: three halls across and three down, and the machines that walk them (see Walker). In the south-west corner, the gallery round a second cistern: J and j as on -12.</summary>
    static readonly string[] Level19 =
    {
        "################################", //  0
        "################################", //  1
        "################################", //  2
        "######.......................###", //  3  the north hall
        "######.####D#####.###D######.###", //  4
        "######.#LLLLLLLL#.#GGGGGG###.###", //  5  records / morgue
        "######.#LLLLLLLL#.#GGGGGG#^^.###", //  6  foot of the stair from -18
        "######.#LLLLLLLL#.#GGGGGG###.###", //  7
        "######.#LLLLLLLL#.#GGGGGG###.###", //  8
        "######.#LLLLLLLL#.#GGGGGG###.###", //  9
        "######.####D#####.###D######.###", // 10
        "######.......................###", // 11  the middle hall
        "######.##########.####D#####.###", // 12
        "######D##########.##PPPPPP##.###", // 13  the plant room, with the wheel in it
        "####JJJJJJJ#XXXX#.##PPPPPP##.###", // 14  the gallery round the cistern / stores
        "####JjjjjjJ#XXXX#.##PPPPPP##.###", // 15
        "####JjjjjjJ#XXXXD.##PPPPPP##.###", // 16
        "####JjjjjjJ#XXXX#.##PPPPPP##.###", // 17
        "####JjjjjjJ#XXXX#.##PPPPPP##.###", // 18
        "####JjjjjjJ#XXXX#.##########.###", // 19
        "####JJJJJJJ######.##########.###", // 20
        "#################.#cccccccc#.###", // 21  cells
        "#############................###", // 22  the south hall
        "################################", // 23
        "################################", // 24
        "################################", // 25
    };

    /// <summary>The floor of that cistern, 4 m under -19, and the stair down from it.</summary>
    static readonly string[] Level19b =
    {
        "################################", //  0
        "################################", //  1
        "################################", //  2
        "################################", //  3
        "################################", //  4
        "################################", //  5
        "################################", //  6
        "################################", //  7
        "################################", //  8
        "################################", //  9
        "################################", // 10
        "################################", // 11
        "################################", // 12
        "################################", // 13
        "################################", // 14
        "#####ooooo######################", // 15
        "#####ooooo######################", // 16
        "#####oooooD.vv##################", // 17  the door at the bottom, and the stair down to -20
        "#####ooooo######################", // 18
        "#####ooooo######################", // 19
        "################################", // 20
        "################################", // 21
        "################################", // 22
        "################################", // 23
        "################################", // 24
        "################################", // 25
    };

    /// <summary>Level -20: more of the walking ones, two tripods in two long rooms, and along the south side another hall with beams across the end of it.</summary>
    static readonly string[] Level20 =
    {
        "################################", //  0
        "################################", //  1
        "################################", //  2
        "####.........................###", //  3  the north hall
        "####.#####D#####.##D########.###", //  4
        "####.#AAAAAAAAA#.#qqqqqqqqq#.###", //  5  armoury / the first tripod, and the book
        "####.#AAAAAAAAA#.#qqqqqqqqq#.###", //  6
        "####.#AAAAAAAAA#.#qqqqqqqqq#.###", //  7
        "####.#AAAAAAAAA#.#qqqqqqqqq#.###", //  8
        "####.#####D#####.##D########.###", //  9
        "####.........................###", // 10  the middle hall
        "####.###D#######.########D##.###", // 11
        "####.#IIIIII####.#bbbbbbbbb#.###", // 12  infirmary / the second tripod
        "####.#IIIIII####.#bbbbbbbbb#.###", // 13
        "####.#IIIIII####.#bbbbbbbbb#.###", // 14
        "####.#IIIIII####.#bbbbbbbbb#.###", // 15
        "####.###########.########D##.###", // 16
        "####.#######^^...............###", // 17  foot of the stair from the cistern
        "####.###########.#ccccccccc#####", // 18  cells
        "####.DSSSSSSSSS#.###############", // 19  stores
        "####.#SSSSSSSSS#.###############", // 20
        "####.###########.###############", // 21
        "####.....................D.vv###", // 22  the long hall, and the beams in front of the door at the east end of it
        "################################", // 23
        "################################", // 24
        "################################", // 25
    };

    /// <summary>-21: the plant-control room, the tripod, and the stair behind a door that is held shut by current.</summary>
    static readonly string[] Level21 =
    {
        "################################", //  0
        "################################", //  1
        "################################", //  2
        "######.........................#", //  3
        "######.##D########.###########.#", //  4
        "######.#qqqqqqqqq#.#CCCCCCCCC#.#", //  5
        "######.#qqqqqqqqq#.#CCCCCCCCC#.#", //  6
        "######.#qqqqqqqqq#.#CCCCCCCCC#.#", //  7
        "######.#qqqqqqqqq#.#CCCCCCCCC#.#", //  8
        "######.#qqqqqqqqq#.#CCCCCCCCC#.#", //  9
        "######.#qqqqqqqqq#.#CCCCCCCCC#.#", // 10
        "######.##D########.#####D#####.#", // 11
        "######.........................#", // 12
        "######.###########.#####.#####.#", // 13
        "######.#MMMMMMMMM#.#####.#####.#", // 14
        "######.#MMMMMMMMMD.#####D#####.#", // 15
        "######.###########.#AAAAAAAAA#.#", // 16
        "######...D.vv#####.#AAAAAAAAA#.#", // 17
        "######.###########.#AAAAAAAAA#.#", // 18
        "######.#XXXX#YYYY#.#AAAAAAAAA#.#", // 19
        "######.#XXXX#YYYY#.#AAAAAAAAA#.#", // 20
        "######.###D####D##.###########.#", // 21
        "######....................#^^..#", // 22
        "################################", // 23
        "################################", // 24
        "################################", // 25
    };

    /// <summary>-22: the way round to the three doors that are for employees only.</summary>
    static readonly string[] Level22 =
    {
        "################################", //  0
        "################################", //  1
        "################################", //  2
        "####...............#############", //  3
        "####.##D##########.###........##", //  4
        "####.#qqqqqqqqqqq#.###.######.##", //  5
        "####.#qqqqqqqqqqq#.###.######.##", //  6
        "####.#qqqqqqqqqqq#.###.######.##", //  7
        "####.#qqqqqqqqqqq#.###.######.##", //  8
        "####.##D##########.###.######.##", //  9
        "####...............###.######D##", // 10
        "####.#####D#######.###.######.##", // 11
        "####.#WWWWWWWWWWW#.....######.##", // 12
        "####.#WWWWWWWWWWW#.##########.##", // 13
        "####.#WWWWWWWWWWW#.##########D##", // 14
        "####.#WWWWWWWWWWW#.##########.##", // 15
        "####.#############.##########.##", // 16
        "####.######^^......##########.##", // 17
        "####.#############.##########D##", // 18
        "####.#SSSSSSSSSSS#.##########.##", // 19
        "####.#SSSSSSSSSSS#.######.....##", // 20
        "####.#####D#######.######.######", // 21
        "####...............######.vv####", // 22
        "################################", // 23
        "################################", // 24
        "################################", // 25
    };

    /// <summary>-23.</summary>
    static readonly string[] Level23 =
    {
        "################################", //  0
        "################################", //  1
        "################################", //  2
        "####..........................##", //  3
        "####.###########.##D#########.##", //  4
        "####.#AAAAAAAAA#.#qqqqqqqqqq#.##", //  5
        "####.#AAAAAAAAA#.#qqqqqqqqqq#.##", //  6
        "####.#AAAAAAAAA#.#qqqqqqqqqq#.##", //  7
        "####.#AAAAAAAAA#.#qqqqqqqqqq#.##", //  8
        "####.#AAAAAAAAA#.#qqqqqqqqqq#.##", //  9
        "####.#AAAAAAAAA#.#qqqqqqqqqq#.##", // 10
        "####.#####D#####.##D#########.##", // 11
        "####..........................##", // 12
        "####.###########.############.##", // 13
        "####.#rrrrrrrrr#.#MMMMMMMMMM#.##", // 14  where the assistant is kept
        "####.#rrrrrrrrr#.#MMMMMMMMMM#.##", // 15
        "####.#rrrrrrrrr#.DMMMMMMMMMM#.##", // 16
        "####.#rrrrrrrrrD.#MMMMMMMMMM#.##", // 17  the door with the skull on it
        "####.#rrrrrrrrr#.#MMMMMMMMMM#.##", // 18
        "####.#rrrrrrrrr#.#MMMMMMMMMM#.##", // 19
        "####.#rrrrrrrrr#.############.##", // 20
        "####.#D#########.############.##", // 21  and the only way on is out of the far side of its room
        "#####..#.................#^^..##", // 22
        "#####.##########################", // 23
        "#####.vv########################", // 24
        "################################", // 25
    };

    /// <summary>-24.</summary>
    static readonly string[] Level24 =
    {
        "##########nttttttttt############", //  0  the test hall: seven metres of it, and nothing of -23 over it
        "########..ntttttttttD.vv########", //  1  the stair up to the control room at one end, the way on at the other
        "########.#nttttttttt############", //  2
        "########.###D###################", //  3  the way into the hall
        "########.###.###################", //  4
        "####..........................##", //  5
        "####.###D######.####D#######.###", //  6
        "####.#AAAAAAAA#.#SSSSSSSSS##.###", //  7
        "####.#AAAAAAAA#.#SSSSSSSSS##.###", //  8
        "####.#AAAAAAAA#.#SSSSSSSSS##.###", //  9
        "####.#AAAAAAAA#.#SSSSSSSSS##.###", // 10
        "####.##########.############.###", // 11
        "####..........................##", // 12
        "####.###D######.####D#######.###", // 13
        "####.#MMMMMMMM#.#WWWWWWWWW##.###", // 14
        "####.#MMMMMMMM#.#WWWWWWWWW##.###", // 15
        "####.#MMMMMMMM#.#WWWWWWWWW##.###", // 16
        "####.#MMMMMMMM#.#WWWWWWWWW##.###", // 17
        "####.##########.############.###", // 18
        "####..........................##", // 19
        "########.######.############.###", // 20
        "########.######.############.###", // 21
        "########.######.############.###", // 22
        "########.######.############.###", // 23
        "######^^......................##", // 24  where the stair from -23 comes down
        "################################", // 25
    };

    /// <summary>-25: a room of desks, one hall with eight doors across it, and at the end of it the way up.</summary>
    static readonly string[] Level25 =
    {
        "########################ppppppp#", //  0  the computer room: seventeen desks, and the stair from -24 comes down straight into it
        "######################^^ppppppp#", //  1
        "########################ppppppp#", //  2
        "########################ppppppp#", //  3
        "########################ppppppp#", //  4
        "###########################D####", //  5  the way out of it
        "###########################.####", //  6  the hallway
        "###########################.####", //  7
        "###########################.####", //  8
        "###########################.####", //  9
        "###########################D####", // 10  the first of the eight
        "###########################.####", // 11
        "###########################.####", // 12
        "###########################.####", // 13
        "###########################D####", // 14
        "###########################.####", // 15
        "###########################.####", // 16
        "###########################.####", // 17
        "###########################D####", // 18
        "###########################.####", // 19
        "###########################.####", // 20
        "###########################.####", // 21
        "######ffffff###############D####", // 22  the room the elevator is in
        "####eDffffff###############.####", // 23  the cage
        "######ffffffD...D...D...D...####", // 24  and the other four, round the corner
        "################################", // 25
    };

    public static readonly string[][] Levels = { Level9, Level10, Level11, Level12a, Level12, Level13, Level14, Level15, Level16, Level17, Level18, Level19, Level19b, Level20, Level21, Level22, Level23, Level24, Level25 };
    public static readonly string[] Names = { "LEVEL  \u22129", "LEVEL  \u221210", "LEVEL  \u221211", "LEVEL  \u221212  \u00b7  THE GALLERY", "LEVEL  \u221212", "LEVEL  \u221213  \u00b7  LABORATORY", "LEVEL  \u221214", "LEVEL  \u221215", "LEVEL  \u221216", "LEVEL  \u221217", "LEVEL  \u221218", "LEVEL  \u221219", "LEVEL  \u221219  \u00b7  THE CISTERN", "LEVEL  \u221220", "LEVEL  \u221221", "LEVEL  \u221222", "LEVEL  \u221223", "LEVEL  \u221224", "LEVEL  \u221225" };
    public const int W = 32, H = 26;
    public static int LevelCount => Levels.Length;

    /// <summary>Where the player wakes up: a cell facing the long hall. (x, y, level)</summary>
    public static readonly Vector3I StartCell = new(6, 6, 0);

    /// <summary>The first (western, upper) cell of each staircase: x, y, and the level it starts on.</summary>
    public static readonly List<Vector3I> StairTops = new();

    public static readonly Vector2I[] Dirs = { new(0, -1), new(1, 0), new(0, 1), new(-1, 0) }; // N E S W

    static Map()
    {
        for (int l = 0; l < Levels.Length; l++)
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    if (At(x, y, l) == 'v' && At(x - 1, y, l) != 'v') StairTops.Add(new Vector3I(x, y, l));
    }

    public static int Mod3(int a) => ((a % 3) + 3) % 3;
    public static bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < W && y < H;
    public static char At(int x, int y, int l) => InBounds(x, y) && l >= 0 && l < Levels.Length ? Levels[l][y][x] : '#';
    public static bool Solid(char c) => c == '#';
    public static bool Hall(char c) => c == '.';
    public static bool Stair(char c) => c == 'v' || c == '^';
    /// <summary>The gallery and the air beside it are one room.</summary>
    public static char Fold(char c) => c == 'j' ? 'J' : c;
    public static bool Room(char c) => c != '#' && c != '.' && c != 'D' && c != 'c' && !Stair(c);

    /// <summary>The last level that is simply 4 m under the one before. Below it is the slide, which goes down as far as this many more levels would.</summary>
    public const int SlideLevel = 8, SlideGap = 16;

    public static float FloorY(int l) => -(l <= SlideLevel ? l : l + SlideGap) * Drop;

    /// <summary>Which level a height belongs to. All the way down the slide you are still on the level you left.</summary>
    public static int LevelOf(float y)
    {
        int k = Mathf.FloorToInt((-y + Drop / 2) / Drop);
        if (k > SlideLevel) k = k <= SlideLevel + SlideGap ? SlideLevel : k - SlideGap;
        return Mathf.Clamp(k, 0, Levels.Length - 1);
    }
    public static Vector3 Center(int x, int y, int l) => new(x * Cell, FloorY(l), y * Cell);
    public static Vector2I CellOf(Vector3 p) => new(Mathf.FloorToInt(p.X / Cell + 0.5f), Mathf.FloorToInt(p.Z / Cell + 0.5f));

    /// <summary>Deterministic per-cell randomness.</summary>
    public static uint Hash(int x, int y, int l, int salt)
    {
        unchecked
        {
            uint h = (uint)(x + 64) * 374761393u + (uint)(y + 64) * 668265263u + (uint)(salt + l * 977) * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            h *= 2654435761u;
            return h ^ (h >> 15);
        }
    }

    public static float Rand(int x, int y, int l, int salt) => (Hash(x, y, l, salt) & 0xFFFFFF) / (float)0x1000000;

    public static bool DoorAxisNS(int x, int y, int l) => !Solid(At(x, y - 1, l)) && !Solid(At(x, y + 1, l));

    /// <summary>The side of a jail cell that gets bars: the first neighbouring hallway (S, N, E, W).</summary>
    public static int JailFront(int x, int y, int l)
    {
        foreach (int d in new[] { 2, 0, 1, 3 })
            if (Hall(At(x + Dirs[d].X, y + Dirs[d].Y, l))) return d;
        return -1;
    }

    public enum Edge { None, Wall, Bars }

    /// <summary>What stands on the boundary between cell (x,y) and its neighbour in direction dir.</summary>
    public static Edge EdgeBetween(int x, int y, int l, int dir)
    {
        int nx = x + Dirs[dir].X, ny = y + Dirs[dir].Y;
        char a = At(x, y, l), b = At(nx, ny, l);
        if (Solid(a) && Solid(b)) return Edge.None;
        if (Solid(a) || Solid(b)) return Edge.Wall;
        bool edgeIsNS = dir % 2 == 0;
        if (Stair(a) || Stair(b))
        {
            if (Stair(a) && Stair(b)) return Edge.None;
            if (edgeIsNS) return Edge.Wall;
            char west = dir == 1 ? a : b, east = dir == 1 ? b : a;
            // you step onto a flight from the west at the top, and off it to the east at the bottom
            return (east == 'v' && !Stair(west)) || (west == '^' && !Stair(east)) ? Edge.None : Edge.Wall;
        }
        if (a == 'D' || b == 'D')
        {
            if (a == 'D' && DoorAxisNS(x, y, l) != edgeIsNS) return Edge.Wall;
            if (b == 'D' && DoorAxisNS(nx, ny, l) != edgeIsNS) return Edge.Wall;
            return Edge.None;
        }
        if (a == 'c' || b == 'c')
        {
            if (a == 'c' && Hall(b) && JailFront(x, y, l) == dir) return Edge.Bars;
            if (b == 'c' && Hall(a) && JailFront(nx, ny, l) == (dir + 2) % 4) return Edge.Bars;
            return Edge.Wall;
        }
        return Fold(a) == Fold(b) ? Edge.None : Edge.Wall;
    }
}
