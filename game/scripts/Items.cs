using System.Collections.Generic;
using Godot;

namespace Nothing;

public class ItemDef
{
    public string Id, Name, Description, Mesh, Book;
    public bool Metal;
    /// <summary>Heavy enough to break something when thrown.</summary>
    public bool Heavy;
    /// <summary>Goes off when it is thrown at something.</summary>
    public bool Explosive;
    /// <summary>Cartridges this adds to what the player is carrying.</summary>
    public int Rounds;
    /// <summary>How it rests in the world: euler degrees and height above the surface.</summary>
    public Vector3 RestRot;
    public float RestLift;
    /// <summary>How it is shown when examined: euler degrees and scale.</summary>
    public Vector3 HeldRot;
    public float HeldScale = 1f;
}

public class BookSpread
{
    public string Left, Right, Sketch;
}

public class Book
{
    public string Title;
    public BookSpread[] Spreads;
}

public static class Items
{
    public static readonly Dictionary<string, ItemDef> All = new();
    public static readonly Dictionary<string, Book> Books = new();

    static void Add(ItemDef d) => All[d.Id] = d;

    static Items()
    {
        Add(new ItemDef
        {
            Id = "pistol", Name = "Service pistol", Mesh = "pistol", Metal = true,
            Description = "Cold, oiled, recently handled. The serial number has been filed off, engraved again, and filed off again.",
            RestRot = new Vector3(90, 0, 0), RestLift = 0.015f, HeldRot = new Vector3(0, 25, 0), HeldScale = 1.0f,
        });
        Add(new ItemDef
        {
            Id = "magazine", Name = "Pistol magazine", Mesh = "magazine", Metal = true, Rounds = 7,
            Description = "Seven rounds. It feels heavier than seven.",
            RestRot = new Vector3(90, 0, 0), RestLift = 0.012f, HeldRot = new Vector3(0, 30, 0), HeldScale = 1.5f,
        });
        Add(new ItemDef
        {
            Id = "rounds", Name = "Loose cartridges", Mesh = "rounds", Metal = true, Rounds = 4,
            Description = "9 mm. Scattered as if dropped by someone leaving in a hurry. Or arriving. Four of them are not corroded.",
            HeldRot = new Vector3(55, 0, 0), HeldScale = 1.6f,
        });
        Add(new ItemDef
        {
            Id = "ammobox", Name = "Box of cartridges", Mesh = "ammobox", Rounds = 12,
            Description = "Fifty rounds, according to the box. There are twelve. Issued to: no one. Return to: level -9.",
            HeldRot = new Vector3(70, 0, 0), HeldScale = 1.4f,
        });
        Add(new ItemDef
        {
            Id = "can", Name = "Rusted can", Mesh = "can", Metal = true,
            Description = "A skull and crossbones under the rust. Something inside shifts a moment after you stop moving it.",
            HeldRot = new Vector3(0, 200, 0), HeldScale = 1.5f,
        });

        Add(new ItemDef
        {
            Id = "chunk", Name = "Lump of concrete", Mesh = "chunk", Heavy = true,
            Description = "Broken out of a wall, or a ceiling. A stub of reinforcing bar sticks out of it like a handle. It would do a lot of damage to anything it was thrown at.",
            HeldRot = new Vector3(20, 35, 0), HeldScale = 1.1f,
        });

        Add(new ItemDef
        {
            Id = "bomb", Name = "Tin bomb", Mesh = "bomb", Metal = true, Explosive = true,
            Description = "A ration tin packed tight and bound with wire, a cap and a stub of fuse on top. Somebody down here made these, carefully, and then stopped. It will go off when it lands. Do not be near.",
            HeldRot = new Vector3(15, 30, 0), HeldScale = 1.2f,
        });

        void BookItem(string tag, string name, string desc)
        {
            Add(new ItemDef
            {
                Id = "book_" + tag, Name = name, Mesh = "book_" + tag, Book = tag, Description = desc,
                HeldRot = new Vector3(78, 0, 0), HeldScale = 0.95f,
            });
        }

        BookItem("liar", "\u201cThe Liar's Ledger\u201d", "A duty ledger. The spine is cracked from being opened to the same page.");
        BookItem("door", "\u201cOn Doors That Close Themselves\u201d", "A maintenance log, bound in green. Someone kept it very carefully.");
        BookItem("catalogue", "\u201cA Catalogue of All Catalogues\u201d", "From the records room. The last pages are warmer than the rest.");
        BookItem("zeno", "\u201cThe Hall of Zeno\u201d", "A surveyor's notebook. Chalk dust falls out when you tilt it.");
        BookItem("visitors", "\u201cField Notes: Do Not Count Them\u201d", "Black cover, no author. The handwriting gets smaller toward the end.");

        BookItem("kennel", "\u201cKennel Register\u201d", "Feeding records from the level below. Something has chewed one corner, thoughtfully.");
        BookItem("minutes", "\u201cMinutes of the Meeting Next Door\u201d", "Typed. The ink on the last page is still wet.");
        BookItem("stairs", "\u201cThe Stair Between\u201d", "A surveyor's count of the steps. The same hand as the notebook about the hall, but shakier.");
        BookItem("ship", "\u201cThe Warden's Ship\u201d", "Bound in the Warden's own colour. Every page has been replaced at least once.");
        BookItem("round", "\u201cThe Last Round\u201d", "An armourer's notebook. It smells of oil and of something burnt.");
        BookItem("pipes", "\u201cOf Pipes and Their Ways\u201d", "A plumber's daybook, swollen with damp. It has been left open, face down, for a long time.");

        Books["pipes"] = new Book
        {
            Title = "Of Pipes and Their Ways",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "THE VALVE WALL, LEVEL \u22129.\nFive lines off one header. Five wheels. A band of paint on each, so that the next man need not learn them the way I did.\n\nOnly one will open at a time. Close the one before you try the next. This is not a fault. I have looked for the mechanism that does it and there is none.\n\nA pipe is a promise that what goes in at one end comes out at the other. Not all of these keep it.",
                    Sketch = "pipes",
                },
                new BookSpread
                {
                    Left = "WHAT EACH ONE DOES.\n\nBlue goes nowhere. I have followed it. It goes nowhere for a considerable distance.\n\nWhite brings water down. It is where the cistern came from. Do not open white if you want to see the floor again.\n\nRed answers. Three knocks, always three, whatever you asked.\n\nYellow carries a smell and nothing else. I do not know what is at the other end and I have stopped wanting to.",
                    Right = "THE ONE THAT MATTERS.\n\nThe line that empties the cistern is not the first, and not the last, and not the one in the middle. It stands next to the last.\n\nIt is painted the colour of the only thing that grows down here. You will find the same paint on the fat riser in the cistern itself, if you lean over the rail.\n\nIt takes most of a minute. Leave it open until the sound stops.\n\n[i]I drained it once to see what was at the bottom. There is a door. I filled it again. I recommend this.[/i]",
                },
            },
        };

        Books["kennel"] = new Book
        {
            Title = "Kennel Register",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "KENNEL REGISTER, LEVEL -10.\n\nKennels: 6. Animals on strength: 5.\n\nRULE. The handler feeds every animal that does not feed itself, and no other.\n\nKennel 4 is empty. It has always been empty. Its bowl is empty every morning and I fill it every night.\n\nA thing that is not there does not feed itself. So I must feed it. So it is fed, so it eats, so it feeds itself. So I must not.",
                    Sketch = "kennel",
                },
                new BookSpread
                {
                    Left = "WEEK 3.\nStopped filling the bowl in kennel 4. That night the howling started. Not from kennel 4. From everywhere a kennel is not.\n\nWEEK 4.\nThe five dogs will not face the fourth kennel. They sleep in a row with their backs to it, largest first, the way they would behind something larger.\n\nWEEK 5.\nFour dogs.",
                    Right = "WEEK 9.\nNo dogs. Six kennels, all opened from the inside. I am still required to enter a number, so:\n\nAnimals on strength: 1.\n\nIt answers the head-count from upstairs. Each time they count the prisoners on -9, it howls once for every one they miss.\n\nIt has never howled fewer than once.\n\n[i]If you can hear it, you were missed.[/i]",
                },
            },
        };

        Books["minutes"] = new Book
        {
            Title = "Minutes of the Meeting Next Door",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "MINUTES OF THE MEETING NEXT DOOR.\n\nPresent: all of us.\nApologies: none are owed.\n\nITEM 1. It was agreed that the meeting cannot be heard through the wall.\n\nITEM 2. It was noted that someone is listening through the wall.\n\nITEM 3. It was agreed to lower our voices until Item 1 is true again.",
                    Sketch = "table",
                },
                new BookSpread
                {
                    Left = "ITEM 4. THE INSPECTION.\nThe listener is to be visited once before the lamps fail, on a night he does not expect.\n\nHe reasons: not the last night, for by then I would expect it. So not the night before, for the same reason. So not any night.\n\nIt was agreed his reasoning is sound.\n\nIt was agreed that he therefore expects no visit, and that any night will now do.",
                    Right = "ITEM 5. The listener has found these minutes.\n\nITEM 6. The listener is reading Item 5.\n\nITEM 7. It was moved that we stop talking whenever he comes close, so that he will come closer.\n\nCarried.\n\nITEM 8. Date of next meeting: when he puts this down.\n\n\n[i]There is an empty chair. We have kept it warm.[/i]",
                },
            },
        };

        Books["stairs"] = new Book
        {
            Title = "The Stair Between",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "SURVEY OF THE STAIR, -9 TO -10.\n\nCounted going down: twenty steps.\nCounted coming up: nineteen.\n\nRepeated forty times. Always twenty down. Always nineteen up.\n\nA stair is the same stair in both directions. So each trip leaves one step behind, below. After forty trips there are forty steps down there that belong to no stair.",
                    Sketch = "stairs",
                },
                new BookSpread
                {
                    Left = "QUESTION.\nTake one step away from a stair and it is still a stair. Take another: still a stair. No single step is the one that stops it being a stair.\n\nSo a stair with no steps is a stair.\n\nSo every floor is a stair, and you are always going down.\n\nI put a spirit level on the corridor floor on -9. It is not level.",
                    Right = "NOTE ON -10.\nIt is older than -9, though it was dug later. The lamps were dead when they were fitted.\n\nThere is no stair down from -10. I looked.\n\nBut I have gone down one step more than I came up, forty times, and the building has to be putting them somewhere.\n\n[i]Do not count the steps. It tells them how many to keep.[/i]",
                },
            },
        };

        Books["ship"] = new Book
        {
            Title = "The Warden's Ship",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "Every year one cell is torn out and rebuilt. New bars, new bolts, new concrete. In forty years no original part of the prison will remain.\n\nThe Warden asks: is it then the same prison?\n\nThe old bars are not thrown away. They are carried down to -10 and set up again, in the same order, by someone.",
                    Sketch = "parts",
                },
                new BookSpread
                {
                    Left = "So there are two prisons. One is new and has the name. One is made of every original part and has no name.\n\nThe sentence was passed on the men in the first prison.\n\nQUESTION FOR THE BOARD.\nWhich one are they serving it in?\n\nANSWER FROM THE BOARD.\nBoth. Concurrently.",
                    Right = "The same is done with the staff. One part a year.\n\nI have had my hands replaced, and my name, and what I remember of the stairs. I am assured it is still me, because the work was gradual.\n\nThe parts they took are downstairs, in order, standing up.\n\nIt walks the same rounds I do. It is more original than I am.\n\n[i]When we meet, one of us is to hand over the keys. Neither of us has been told which.[/i]",
                },
            },
        };

        Books["round"] = new Book
        {
            Title = "The Last Round",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "ARMOURY NOTE.\n\nIssued: one pistol, seven rounds.\nReturned: one pistol, seven rounds, and a report that all seven were fired.\n\nThe report is true. I counted the holes.\n\nThe magazine is also true. I counted the rounds.\n\nBoth were counted by me, so one of me is lying.",
                    Sketch = "round",
                },
                new BookSpread
                {
                    Left = "THE ARGUMENT.\nA man is told: you will need your last round, and you will not know it is the last until it is gone.\n\nHe reasons: then I will always keep one back. But a round kept back for ever is never fired, so the one before it was the last, and I knew it.\n\nSo he may fire that one too.\n\nBy this argument he may fire them all.",
                    Right = "WHAT I FOUND.\nBullets do go into the walls here. The walls keep them. That much is ordinary.\n\nWhat I shot at was not there when I fired. It was standing there again afterwards, with the holes already in it. Old ones, healed round the edges.\n\nIt had turned so they would line up.\n\n[i]Count what you load. Count what you fire. When the numbers differ, stop. Do not look behind you to see who made up the difference.[/i]",
                },
            },
        };

        Books["liar"] = new Book
        {
            Title = "The Liar's Ledger",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "ENTRY 1.\nEvery entry in this ledger is false.\n\nENTRY 2.\nEntry 1 is true.\n\nENTRY 3.\nThe prisoner in cell 14 does not exist. He has asked me to record that he said so.\n\nENTRY 4.\nI did not write entry 3.",
                    Sketch = "grey",
                },
                new BookSpread
                {
                    Left = "ENTRY 5.\nHeadcount at lights-out: forty. Cells: forty. Prisoners found at morning count: forty-one. No cell held two.\n\nENTRY 6.\nRecounted. Forty. One of the forty tells me he was not here yesterday. The other thirty-nine agree with him.\n\nENTRY 7.\nThey are right. I checked yesterday's entry. It is this one.",
                    Right = "ENTRY 8.\nIf you are reading this, the ledger has been found, and so it was lost, and I never lose the ledger.\n\nTherefore you are not reading this.\n\nENTRY 9.\nPlease put it back where you did not find it.\n\n\n[i]this is the last entry\nthis is the last entry\nthis is the last entry\nthis is the last entry[/i]",
                },
            },
        };

        Books["door"] = new Book
        {
            Title = "On Doors That Close Themselves",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "WORK ORDER 0031.\nDoor 7-C reported closing without cause. Inspected hinges and frame. No closer is fitted. Door hangs dead level. No draught: there is no outside for a draught to come from.\n\nWORK ORDER 0032.\nStood in the corridor four hours. Door did not move. Turned to pick up my lamp. Door was shut.\n\nI did not hear it. Everyone else on the level did.",
                    Sketch = "doorway",
                },
                new BookSpread
                {
                    Left = "FINDINGS.\n\n1. A door only closes behind someone.\n2. It has never closed in front of anyone.\n3. Therefore the door knows which way you are facing.\n4. A door cannot know anything.\n5. Therefore it is not the door.\n\nI have tried walking backwards. It closed the one I was not looking at.",
                    Right = "RECOMMENDATION.\nRemove all doors on level -9.\n\nADDENDUM.\nDoors removed and stacked in the store room. Doors removed: 31.\nDoors on the level this morning: 31.\n\nADDENDUM.\nIf you turn fast enough you will see it finish closing. You will not see what closed it. I am told that is the kinder outcome.\n\nDo not try to be faster than that.",
                },
            },
        };

        Books["catalogue"] = new Book
        {
            Title = "A Catalogue of All Catalogues",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "PREFACE.\nThis volume lists every catalogue in the Records Room that does not list itself.\n\nThe compiler was asked whether this volume should appear in its own pages.\n\nIf it is listed, it lists itself, and must be struck out.\nIf it is struck out, it does not list itself, and must be entered.\n\nThe compiler entered it on Mondays and struck it out on Tuesdays for eleven years.",
                    Sketch = "radial",
                },
                new BookSpread
                {
                    Left = "ITEM 1.  Catalogue of Cells\n   (40 entries; 41 cells)\nITEM 2.  Catalogue of Keys\n   (one key, listed forty times)\nITEM 3.  Catalogue of Staff, Living\nITEM 4.  Catalogue of Staff, Otherwise\n   (same names, same order)\nITEM 5.  Catalogue of Specimens\n   See plate. Eight were received. The ninth was already in the count when the jars arrived.\nITEM 6.  Catalogue of Exits\n   (no entries)\nITEM 7.  Catalogue of Readers of This Catalogue",
                    Right = "ITEM 7 has one entry.\n\nIt was blank when this book was bound.\n\nIt is in your handwriting.\n\n\n\nITEM 8.  This volume.\nITEM 8.  [s]This volume.[/s]\nITEM 8.  This volume.\nITEM 8.  [s]This volume.[/s]",
                },
            },
        };

        Books["zeno"] = new Book
        {
            Title = "The Hall of Zeno",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "To leave by the long hall you must first walk half of it.\n\nBefore that, half of the half. Before that, half again.\n\nThere are infinitely many halves and a finite number of steps in you. So you cannot leave.\n\nSo far this is only arithmetic, and arithmetic can be argued with. I argued with it. I walked the long hall end to end. It took nine minutes.\n\nI arrived at the door I had started from.",
                    Sketch = "penrose",
                },
                new BookSpread
                {
                    Left = "SURVEY NOTES.\nPaced the main corridor east: 24 bays.\nPaced it again: 24 bays. Same stain in bay 9. Same bullet strikes in bay 17.\n\nDid not turn around. Did not climb or descend.\nBay 25 is bay 1.\n\nChalked an X on the wall and walked away from it. Found the X ahead of me.\n\nThe chalk was still in my hand, and the X was older than I am.",
                    Right = "CONCLUSION.\nThe building is not large. It is only unwilling to end.\n\nSECOND CONCLUSION.\nSomething upstairs walks the same loop. I hear it overhead, a little behind me, keeping pace.\n\nThere is no upstairs. I have seen the plans. No stair here goes up.\n\nTHIRD CONCLUSION.\nIt is not behind me. I am behind it.\n\nOne of us will lap the other.",
                },
            },
        };

        Books["visitors"] = new Book
        {
            Title = "Field Notes: Do Not Count Them",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "They were here before the building. The building was poured around them, the way you pour a floor around a pipe.\n\nThey do not use the doors. They use the fact that you used the door.\n\nRule: do not count them. A count needs a first one and a last one, and they have neither. Every time I counted I got one more than there were.\n\nAfterwards, there were.",
                    Sketch = "hand",
                },
                new BookSpread
                {
                    Left = "Things I have established:\n\n- They are never in a room you are looking at.\n- They have always just left the room you are looking at.\n- These are the same fact.\n\n- The footsteps in the next corridor are yours, from later.\n- The footsteps overhead are also yours. I do not know from when.\n\n- The pistol does nothing. I have fired nine rounds from a seven-round magazine and it is still full.",
                    Right = "Last note.\n\nI drew the hand from memory. Seven fingers. I counted them twice, which was the mistake.\n\nIf this notebook is found: I am not missing. I know exactly where I am. I am one wall away, walking the same way you are, and I can hear you reading.\n\nThere is literally nothing to be scared of.\n\nI have looked. It is here. It is nothing. It is literal.",
                },
            },
        };
    }
}
