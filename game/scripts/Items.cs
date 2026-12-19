using System.Collections.Generic;
using Godot;

namespace Nothing;

public class ItemDef
{
    public string Id, Name, Description, Mesh, Book;
    public bool Metal;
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
            Id = "magazine", Name = "Pistol magazine", Mesh = "magazine", Metal = true,
            Description = "Seven rounds. It feels heavier than seven.",
            RestRot = new Vector3(90, 0, 0), RestLift = 0.012f, HeldRot = new Vector3(0, 30, 0), HeldScale = 1.5f,
        });
        Add(new ItemDef
        {
            Id = "rounds", Name = "Loose cartridges", Mesh = "rounds", Metal = true,
            Description = "9 mm. Scattered as if dropped by someone leaving in a hurry. Or arriving.",
            HeldRot = new Vector3(55, 0, 0), HeldScale = 1.6f,
        });
        Add(new ItemDef
        {
            Id = "ammobox", Name = "Box of cartridges", Mesh = "ammobox",
            Description = "Fifty rounds, according to the box. Issued to: no one. Return to: level -9.",
            HeldRot = new Vector3(70, 0, 0), HeldScale = 1.4f,
        });
        Add(new ItemDef
        {
            Id = "can", Name = "Rusted can", Mesh = "can", Metal = true,
            Description = "A skull and crossbones under the rust. Something inside shifts a moment after you stop moving it.",
            HeldRot = new Vector3(0, 200, 0), HeldScale = 1.5f,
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
