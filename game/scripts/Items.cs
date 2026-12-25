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
    /// <summary>The same, for the rifle. The two do not share.</summary>
    public int RifleRounds;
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
    /// <summary>The sketch goes under the writing on the left page, not on the right one.</summary>
    public bool Under;
    /// <summary>An address on this spread that L opens.</summary>
    public string Link;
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
            Id = "laptop", Name = "Laptop computer", Mesh = "laptop", Metal = true,
            Description = "A black laptop, the kind that folds and goes under an arm. It has one program open and has never been asked to open another. It talks to a door.",
            RestLift = 0.002f, HeldRot = new Vector3(18, 200, 0), HeldScale = 0.9f,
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

        Add(new ItemDef
        {
            Id = "rifle", Name = "Rifle", Mesh = "rifle", Metal = true,
            Description = "Black, heavier than it looks, and cleaner than anything else down here. Somebody kept it ready for one particular thing. The magazine in it is empty.",
            RestRot = new Vector3(90, 0, 0), RestLift = 0.02f, HeldRot = new Vector3(0, 25, 0), HeldScale = 0.42f,
        });
        Add(new ItemDef
        {
            Id = "riflemag", Name = "Rifle magazine", Mesh = "riflemag", Metal = true, RifleRounds = 20,
            Description = "Twenty rounds, counted and counted again: there are tally marks scratched down the side. Twenty is all there are.",
            RestRot = new Vector3(90, 0, 0), RestLift = 0.012f, HeldRot = new Vector3(0, 30, 0), HeldScale = 1.4f,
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

        BookItem("seventeen", "\u201c17 People Later\u201d", "A thin book with a dark red cover. One page has been written on. The pen was pressed very hard.");
        BookItem("orientation", "\u201cOrientation for New Staff\u201d", "Printed, stapled, and stamped on every page. The stamp says the page does not exist.");
        BookItem("containment", "\u201cContainment Register, Wing C\u201d", "A blue register, one line to an enclosure. The lines for number seven are in a different hand each day.");
        BookItem("incident", "\u201cIncident Summary\u201d", "Typed in a hurry and never filed. Somebody has corrected it in pencil, and then corrected the corrections.");
        BookItem("petrov", "\u201cWhat I Know\u201d", "A black notebook with J. PETROV on the cover. Most of the pages have been torn out, carefully, by their owner.");

        BookItem("water", "\u201cOf Water and Where It Would Rather Go\u201d", "The plumber's second daybook, drier than the first and angrier. The same hand, pressing harder.");
        BookItem("howls", "\u201cHowls\u201d", "A black notebook, left open on the desk with the pencil still on it. Columns of tally marks. The same J. PETROV inside the cover.");
        All["book_howls"].Mesh = "openbook";
        All["book_howls"].HeldRot = new Vector3(60, 0, 0);
        All["book_howls"].HeldScale = 0.7f;

        BookItem("dontread", "\u201cDON'T READ ME\u201d", "A red book. It says DON'T READ ME on the front, in gold, and there is a skull under that in case the gold was not clear.");
        BookItem("trial", "\u201cThe Court Record\u201d", "The record of one sitting, taken down by somebody who was not paid enough to leave anything out.");

        BookItem("csharp", "\u201cC# Code\u201d", "A green book, much thumbed. Somebody learned what is in it in a hurry, and wrote it out again for whoever came next.");
        Books["csharp"] = new Book
        {
            Title = "C# Code",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "WHAT THE MACHINE WANTS.\n\nThe machine by the door does exactly what its file says, and nothing that the file does not say. It cannot be argued with. It can only be rewritten.\n\nThe language of the file is called C#. Said: see sharp.\n\nAnything after two strokes, // like this, is a note for people. The machine does not read notes. Do not look for the lock in the notes.\n\nEvery instruction ends with a semicolon ;\nLeave one off and it refuses the whole file, and tells you the line it stopped at.",
                    Right = "THINGS IT REMEMBERS.\n\n    int cells = 40;\n\nThis makes a box called cells and puts 40 in it. The first word says what kind of thing the box may hold:\n\nint  -  a whole number: 7, 40, 0\nbool  -  true or false, nothing else\nstring  -  writing, kept in \"quotation marks\"\n\nChange what comes after the = and you have changed what it remembers.\n\nconst in front means nothing in the file may change the box while the file runs. You, at a keyboard, still may.\n\nCapitals matter. true is a value. True is a mistake.",
                },
                new BookSpread
                {
                    Left = "ASKING.\n\nThese compare two things, and the answer is always true or false:\n\n==   is the same as\n!=   is not the same as\n<    is less than\n>    is more than\n<=   is less than, or the same\n>=   is more than, or the same\n\nOne = PUTS a value in a box. Two == ASK whether two things are equal. The machine will not forgive you for confusing them.\n\nSums work as you would hope: + - * and /\nSo   12 - 5 == 7   is true.",
                    Right = "JOINING.\n\n&&   and: true only when both sides are true\n||   or: true when either side is true\n!    not: turns true into false, and back\n\nWhen && and || stand in one line with no brackets round them, the machine does every && first and only then the ||. So\n\n    a && b || c\n\nmeans: (a and b), or else c. If c alone is true the whole line is true, whatever a and b have to say about it.\n\nMore people have been shut in by that than by any bolt.",
                },
                new BookSpread
                {
                    Left = "METHODS.\n\nA method is a question with a name:\n\n    bool Dark()\n    {\n        return lamps == 0;\n    }\n\nThe first word is the kind of answer it gives. The braces { } hold what it does. return hands the answer back, and nothing after a return is done: the method is over.\n\nAnywhere else in the file, writing   Dark()   asks the question and stands for its answer. To know what a line does, go and read every method it asks, to the bottom.",
                    Right = "IF.\n\n    if (keys > 0)\n    {\n        return true;\n    }\n    return false;\n\nWhen what is in the brackets is true, the machine does what is inside the braces. When it is false it steps over them and carries on underneath.\n\nSo read a method from the top, as the machine does, with the real values in your head. The first return it reaches is the answer. It never gets to the others.",
                },
                new BookSpread
                {
                    Left = "THE DOOR.\n\nThe door asks its file one question, Locked(), and it opens when the answer is false. That is all it does.\n\nSo there is no number to find. Follow Locked() down from its first line, find out why it answers true, and change the file until it cannot.\n\nThere is more than one way. Some of the ways are traps, left by the man who wrote it. He tells you which, if you read what the file does and not what he wrote beside it.",
                    Right = "WHEN IT REFUSES.\n\nIf the file no longer makes sense the machine says so, and gives the number of the line. Most often:\n\n-  a semicolon has gone\n-  a brace { has lost its }\n-  a capital where there was none\n-  a number put in a box for true or false\n\nIf you have made a ruin of it, the machine will put the file back the way he left it. It does not think less of you.\n\n[i]It does not think. I have checked.[/i]",
                },
            },
        };

        BookItem("electricity", "\u201cOn Electricity\u201d", "A yellow book with a burn across one corner. A works manual, written by somebody who had seen what happens, for people who had not yet.");
        Books["electricity"] = new Book
        {
            Title = "On Electricity",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "WHAT COMES DOWN THE PIPE.\n\nThe elevator is fed at four hundred and eighty volts, three phase. Five wires come out of the conduit into its box, and every one of them has a job.\n\nThree are PHASES. They are the ones that do the work, and the ones that kill. Each is live against the other two and against anything you are standing on.\n\nOne is the NEUTRAL. The small things in the box, the coil and the relays, send their current home along it.\n\nOne is the GROUND. It carries nothing at all until the day something goes wrong, and on that day it is the only wire in the box that is on your side.",
                    Right = "HOW TO TELL THEM APART.\n\nBy colour. At this voltage the colours are not the ones in a house, and a man who wires this box like a house does it once.\n\nBROWN, ORANGE and YELLOW are the three phases. Which of them comes first I will not tell you, because the man who is told never checks, and the box will tell you itself.\n\nGREY is the neutral. Grey is not a phase, however much it looks like something that ought to be.\n\nGREEN is the ground. Green is the ground everywhere, in every building, at every voltage. If you remember one thing, remember green.",
                },
                new BookSpread
                {
                    Left = "READ THE RAIL.\n\nNobody who builds a box like this leaves you to guess. On the rail at the bottom are four terminals with letters stamped in the steel, and beside them a bar of bare copper bolted straight to the cabinet.\n\nThe letters are not decoration. L is for LINE, and a line is a phase. The other letter you can work out. The bar has no letter, and needs none: think about which wire ought to be fastened to the steel you are leaning on.\n\nFive wires, five places. Decide what each wire IS, and the rail tells you where it lives.",
                    Right = "ONE WIRE, ONE SCREW.\n\nA screw holds one wire. Put a second under it and the first comes out, and then you have a live end loose in a steel box, which is the worst thing there is to have.\n\nLeave nothing hanging. A wire with no home is not out of the way. It is waiting.\n\nWhen all five are under a screw, and each is under a screw of its own kind, you have done all that can be done by thinking. The rest is found out by closing the handle, and the pages after this one are about that.\n\n[i]There were five of us on the crew that put this box in. I do not know who took it apart.[/i]",
                },
                new BookSpread
                {
                    Left = "WHY THE ORDER MATTERS.\n\nA three-phase motor turns because the three phases arrive one after another, round and round, and the motor follows them.\n\nPut them on the line terminals in the wrong order and they arrive the other way round. The motor runs perfectly, backwards, and the car goes down when it is told to go up. There is a relay in the box whose only work is to notice this and let go.\n\nThere are only two ways round a circle. So with three phases on three line terminals you are either right or exactly backwards, and never anything else. Backwards is one exchange away from right.",
                    Right = "BEFORE YOU PUT A HAND IN.\n\nOpen the disconnect. Handle DOWN is open, and open is dead. Handle UP is closed, and closed is live, all of it, every screw.\n\nThere is no careful way to move a live wire. Open it, do the work, take your hands out, and only then close it.\n\nClosing it is the test. If you were right it holds, and the motor runs up. If you were wrong it tells you at once, and what it tells you is worth listening to, because it is different for each mistake.\n\n[i]A wire you believe is dead is the only kind that has ever killed anybody.[/i]",
                },
                new BookSpread
                {
                    Left = "WHAT IT IS TELLING YOU.\n\nA bang, and the handle is thrown open:\na phase is touching something it should never touch. It is loose, or it is on the copper bar. Look for a phase colour in the wrong place.\n\nA crack from the control board, and it trips:\na phase is on the neutral's terminal. The small things were given the whole voltage.\n\nIt holds a moment, then trips quietly:\nthe neutral and the ground have changed places. Current is coming home on the ground.",
                    Right = "It closes and nothing happens:\nthe green is not where green belongs. The box will not start without a ground, and it is right.\n\nIt closes and the contactor chatters:\nthe grey is not where grey belongs.\n\nIt closes, the motor starts, and lets go again:\neverything is in its place but the phases are going round the wrong way. Open it. Exchange any two phases. Close it.\n\nIt closes and stays closed, and you can hear the motor settle:\nleave it alone. Shut the door of the box if it still has one, and go and see whether the elevator agrees.",
                },
            },
        };

        BookItem("eight", "\u201cEight Doors\u201d", "A thin red book, left on a table where nobody going out of that door could miss it. The hand is Petrov\u2019s, and it is in a hurry.");
        Books["eight"] = new Book
        {
            Title = "Eight Doors",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "THIS IS THE BOTTOM.\n\nThere is nothing under this floor. There is one way out of it, and it is up: an elevator, at the far end of the hall that begins behind this table.\n\nBetween here and the elevator there are eight doors.\n\nRead all of this before you open the first one. You will not have the time afterwards. In this room nothing is counting. In the hall, something is.",
                    Sketch = "doorway",
                },
                new BookSpread
                {
                    Left = "WHAT IS COMING.\n\nYou have heard it howl, on the way down. It has always been a long way off.\n\nThe moment you step into the hall it knows where you are, and it starts down. You will hear it, over and over, nearer each time.\n\nIt takes two minutes to get to this floor.\n\nAfter that it comes along the hall behind you, one door at a time. If it gets into the same stretch of hall as you, the lamps go out, and that is all.",
                    Right = "THE DOORS.\n\nEvery one of the eight opens by itself, when it is working, for anything that comes near it.\n\nFor you. For the machines that walk the halls. For it.\n\nSo a door that works does not slow it down at all. It walks through.\n\nA door only costs it time if it is SHUT and NOT WORKING when it gets there. Then it has to break it.\n\nGetting a door open is half of the job. The other half is leaving it shut and useless behind you.",
                },
                new BookSpread
                {
                    Left = "DOORS 1, 3, 5 AND 7 ASK A FILE.\n\nA machine beside each, and another on the far side.\n\nThe file says whether the door opens. As found, they all say no. Change the file until it says yes, F5, and go through.\n\nThen, at the machine on the far side, put the file back: F8, and F5. The door locks behind you.\n\nA locked door takes it forty seconds.\n\n[i]They are not all the same file.[/i]",
                    Right = "DOORS 2, 4, 6 AND 8 WANT CURRENT.\n\nNo file. Beside each is a box of four wires and four screws. Where each wire goes is written on the wall across from the box.\n\nPut the wires right and the door opens.\n\nThen SHOOT THE BOX. The door stops as it stands, open. Go through, and push it shut by hand.\n\nA dead door that is shut takes it a whole minute.\n\nShoot the box first and that door never opens again.",
                },
                new BookSpread
                {
                    Left = "PAST THE EIGHTH.\n\nA room, a desk, and the cage.\n\nThe cage wants current too, and the file on that desk decides who gets it.\n\nOnce you are through the eighth door you have five minutes, whatever you did behind you. Give the cage what it wants, get in, press UP.\n\nMachines walk this floor: three in this room, one in each stretch of hall. The doors open for them too. Keep four rounds for the four boxes.",
                    Right = "IF YOU HAVE MADE A MESS OF IT.\n\nA box shot too soon. A door locked with you on the wrong side of it.\n\nThen begin again: Esc, and R, and R again. The whole floor goes back to how you found it, and so do you.\n\nIf it catches you, the same.\n\nI do not know what is at the top. I know what is down here.\n\n[i]I got as far as the seventh.\n\n\u2014 J. P.[/i]",
                },
            },
        };

        BookItem("stations", "\u201cWho Sits Where\u201d", "A grey book with a plan of a room on the front. Somebody kept it for a room full of people, and went on keeping it after there was nobody to keep it for.");
        Books["stations"] = new Book
        {
            Title = "Who Sits Where",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "THE COMPUTER ROOM, LEVEL \u221217.\n\nSeventeen desks, and for a while a person at every one. I kept this book because I was the one who was asked, every morning, where somebody sat and what their machine was for.\n\nThe desks are numbered. Number 01 is in the corner on the left of the big screen as you stand facing it, and they go on round the walls the way a clock goes. The four in the middle of the floor come last. Every desk has its number on a plate above the screens.\n\nMost of them do nothing now. Six still talk to the building, and those six are the ones I have marked.",
                    Sketch = "stations",
                },
                new BookSpread
                {
                    Left = "WHAT THEY ARE FOR, AND THE WORD EACH WANTS.\n\n02   LASER CONTROL\n       left signed in. Nobody will sign it out now.\n\n03   CAMERAS\n       watching\n\n06   DEFENCE STATUS\n       ceiling\n\n10   PUMPS AND DRAINS\n       wetfeet\n\n12   LASER BACKEND\n       ramesh\n\n14   LIFT\n       updown\n\nThe other eleven were people's own, and people took their words with them.",
                    Right = "THE TRAVELLING BARRIERS.\n\nThere are two: one across the way down from \u221218, one across the way down from \u221220. Both are sent from desk 02, and from nowhere else. Press 1 for the upper, 2 for the lower.\n\nA barrier that is sent runs the whole length of its hall, turns, and runs back. As it is set, it does not wait at the far end. The door behind it can be reached only while it is away.\n\nFrom desk 02 to the door on \u221218 is a hard run and can just be done. From desk 02 to the door on \u221220 cannot be done at all, by anybody, while they come straight back. That was the idea of whoever set it.",
                },
                new BookSpread
                {
                    Left = "DESK 12.\n\nControl only sends them. What they DO when they get to the far end is not decided at desk 02. It is decided by a file on desk 12, the backend, and the file is called lasers.cruc.\n\nIt is not written in what the door upstairs was written in. It is CRUC, the plant's own: contemplative, recognisable, usable. It reads much the same.\n\nNear the top is one line:\n\n       StopAtEnd=false\n\nFalse, and a barrier turns at the end of its hall and comes back to its door. True, and it stops at the end and stands there.",
                    Right = "When you have changed it, F5 saves the file and starts the service again, and it tells you what the barriers will now do.\n\nBoth barriers go by the one file.\n\nThen go back to desk 02 and send it. It will go to the far end of its hall and stay there, and the door is yours for as long as the file says true. There is no need to run.\n\nPut it back to false and whatever is standing at the end comes home.\n\n[i]I changed it once, to see. Then I changed it back, and I have thought about that every day since.[/i]",
                },
                new BookSpread
                {
                    Left = "THE ONES THAT WALK.\n\nDesk 06 counts them for you. I will tell you what desk 06 does not.\n\nThey go up and down a length of hall each, and they go to anything they hear. A shot. A door, opened or shut. Something thrown, where it lands. Somebody running. Walking they do not hear, unless you are nearly on top of them.\n\nWhat they see they follow for as long as they can see it, and when they cannot they go to where they saw it last, and stand, and then go home.",
                    Right = "They cannot open a door.\n\nNobody gave them hands. A shut door is a wall to them, and an open one is not. Before you run anywhere on \u221219 or \u221220, know which doors are shut behind you and which are not.\n\nThey can be killed. It takes a good deal more than the ones on the ceiling.\n\n[i]If you are reading this on \u221220 then you came down past them, and you know all this already. I am sorry. I wrote it in the order I thought of it.[/i]",
                },
            },
        };

        Books["dontread"] = new Book
        {
            Title = "DON'T READ ME",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "DON'T JOIN THE SERVER,\n\nhttps://discord.gg/fF3gEGjpas",
                    Sketch = "skull", Under = true, Link = "https://discord.gg/fF3gEGjpas",
                },
            },
        };

        Books["trial"] = new Book
        {
            Title = "The Court Record",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "10:35 P.M.: His Honor Judge Rattles bangs gavel loudly; yells for order.\n\n10:35 P.M.-10:37 P.M.: Everyone ignores him; His Honor Judge Rattles continues to bang his gavel and yell; a crack appears on the table.\n\n10:38 P.M.: His Honor Judge Rattles addresses the audience in very strong terms; threatens bodily discomfort.\n\n10:38 P.M.: Audience ignores His Honor Judge Rattles.",
                    Right = "10:39 P.M.: His Honor Judge Rattles threatens to cut off pizza allowance.\n\n10:39 P.M.: Audience goes silent.\n\n10:39 P.M.: His Honor Judge Rattles addresses the defendent and asks him if he has any last words.\n\n10:40 P.M.: Defendent asks His Honor Judge Rattles if he may use language offensive to the French.\n\n10:40 P.M.: Request is denied by His Honor Judge Rattles.",
                },
                new BookSpread
                {
                    Left = "10:41 P.M.: Defendent meditates for exactly twenty seconds and explodes into a tyrade on people who go less than 95 MPH on the interstate.\n\n10:45 P.M.: His Honor Judge Rattles sympathizes and tries to empathize, fails, and dashes the prosecution as smarmy know-it-alls.\n\n10:45 P.M.: Jury disappears for ten seconds, comes back and says that the defendent and the prosecution are to share the same cell for exactly five minutes.",
                    Right = "10:45 P.M.: His Honor Judge Rattles blasts the jury as bought-out chowderheads, and agrees with the decision.\n\n10:46 P.M.: His Honor Judge Rattles and the jury cordially ask each other out to dinner at Frenchie's Wild Knockout, both agree and neither pay. Audience stays to share drinks and opinions.",
                },
            },
        };

        Books["water"] = new Book
        {
            Title = "Of Water and Where It Would Rather Go",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "LEVEL \u221214. THE SOUTH HALL.\n\nIt burns. I have put it out four times this month and it has lit itself four times. There is nothing in it to burn. I have stopped asking what it burns.\n\nThere are heads over that hall, good brass ones, and they have never once opened on their own. The glass in them is supposed to break in a fire. The glass is fine. It likes the fire.\n\nSo it must be done by hand, from the plant room.",
                    Sketch = "sprinkler",
                },
                new BookSpread
                {
                    Left = "THE PLANT ROOM.\n\nThe main cracked in the winter and the tank in the floor there has stood brim full since. Good. That is all the water the hall will ever need, and it is already down here.\n\nThree lines come off the wall, and a wheel on each.\n\nBLUE drinks from the tank.\n\nRED goes down to the sump.\n\nYELLOW climbs to the heads over the south hall.",
                    Right = "Now understand water. Water is lazy. It will always go down before it will go up, and it will go nowhere at all if it is not let in.\n\nWhoever was here before me left the red wheel open, and so every drop that came into those pipes went straight down the sump, and the hall burned.\n\nLet it in. Take away the way down. Leave it only the way up, and it will go up, complaining.\n\n[i]And leave the wheels alone afterwards. The hall remembers how to burn.[/i]",
                },
            },
        };

        Books["howls"] = new Book
        {
            Title = "Howls",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "HOW MANY TIMES IT HOWLS IN THIRTY MINUTES.\n\nBy my watch, from this chair, one line to each half hour.\n\n0100   \u2013   3\n0130   \u2013   3\n0200   \u2013   5\n0230   \u2013   4\n0300   \u2013   7\n0330   \u2013   9\n0400   \u2013   8\n0430   \u2013   11\n0500   \u2013   12\n0530   \u2013   14\n0600   \u2013   18\n\nI will make use of these last two for sealing the door to -15.\n\n\u2013 Petrov",
                    Sketch = "tally",
                },
                new BookSpread
                {
                    Left = "It is not howling at anything. I thought at first that it was calling, and then that it was hurt. It is neither. It is counting, the way I am counting, and it is ahead of me.\n\nThe numbers go up. They do not go up evenly, and I have stopped looking for the rule. There is a rule. I would rather not have it in my head.",
                    Right = "I stopped at 0600. Not because it stopped.\n\nThe door at the end of the long hall is the last one before the way the specimens came in. It only takes a number. The thing that got out has never worked a lock, and the one that runs does not seem to need to.\n\n[i]If the door is standing open when you find it, do not be glad. Something will be along to shut it.[/i]",
                },
            },
        };

        Books["seventeen"] = new Book
        {
            Title = "17 People Later",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "I'm writing this down before I lose the chance. It has just come my mind, and my gun is empty and the howls are increasing in nearness and regularity. I think I've been found out.\n\nHowever, here is what I have to say:\n\n17 people later.\n\nNow, is this 17 people gained or 17 people lost? That is the question.\n\n\u2013 Jack Petrov",
                    Sketch = "seventeen",
                },
            },
        };

        Books["orientation"] = new Book
        {
            Title = "Orientation for New Staff",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "WELCOME TO THE LOWER LEVELS.\n\nYou have been told you work at a prison. You do. Levels \u22129 to \u221212 are a prison, staffed and inspected as one, and it holds real prisoners.\n\nIt is also the reason nobody asks what else is in the building. A prison explains the fences, the guards, the deliveries at night, and the fact that people go in and are not seen again.\n\nThe laboratory begins on \u221213. It is run partly by the government and partly by nobody you will meet.",
                    Sketch = "plan",
                },
                new BookSpread
                {
                    Left = "WHAT WE KEEP.\n\nAnimals that are in no book, and things that are not animals. They are brought up from below, one at a time, and each is given an enclosure and a number. Nothing here has a name.\n\nOur work is to keep each one apart: from the others, from the prison, and from you.\n\nThe prisoners upstairs are a convenience. A prison is a good place to keep people, and now and then the work needs people.",
                    Right = "RULES.\n\n1. Never be alone with an enclosure.\n2. Do not describe a specimen. Not aloud, not in writing, not to yourself.\n3. If you find you have written something you do not remember writing, hand it in and report to Examination.\n4. Doors here stay as you leave them. If one does not, do not close it again. Walk away from it and tell someone.\n5. You will not see the specimens. If you believe you have seen one, see rule 3.",
                },
            },
        };

        Books["containment"] = new Book
        {
            Title = "Containment Register, Wing C",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "ENCLOSURES 1 TO 9. DAILY.\n\n1. Fed. Quiet.\n2. Fed. Asleep, or doing what it does instead.\n3. Did not eat. Ate the bowl.\n4. Fed.\n5. Howled at 0300 and at 0300 again. Clocks checked. Clocks correct.\n6. Fed.\n7. Resident: one. Does not eat. Has no shape the two of us on shift can agree on, so by rule 2 neither of us has written one down.\n8. Fed.\n9. Empty. Has always been empty. Keep it locked.",
                    Sketch = "cells",
                },
                new BookSpread
                {
                    Left = "NUMBER 7, CONTINUED.\n\nTues. The inner door of 7 was found shut. It had been left open for cleaning. Doors do not close by themselves. Engineering came down, agreed that they do not, and left quickly.\n\nWed. The corridor outside 7 is longer than it was. Paced it twice. Got two numbers.\n\nThurs. Harlan, who feeds 7, has started a ledger. He says it is the duty ledger. It is not the duty ledger. He will not let it out of his hand.",
                    Right = "Fri. Three more of the staff are writing. Two of the prisoners upstairs are writing, and nobody has given them paper.\n\nIt does not do anything to them. It only lets them think one thing that cannot be true, very clearly, and then they have to write it down to get it out. It does not get out.\n\nSat. Enclosure 7 is empty.\n\nEnclosure 7 is locked. From the inside.\n\nEnclosure 9 is not empty.",
                },
            },
        };

        Books["incident"] = new Book
        {
            Title = "Incident Summary",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "SUMMARY FOR THE DIRECTORATE.\n\nOne specimen (Wing C, no. 7) is no longer contained. It has not left the building. We do not think it wants to.\n\nWhat it does:\n\nIt moves things that should stay still. Doors close behind people. A corridor is walked twice and counted differently. A stair has more steps going down than coming up.\n\nNone of this is possible. Engineering has stopped saying so.",
                    Sketch = "plan",
                },
                new BookSpread
                {
                    Left = "WHAT IT DOES TO PEOPLE.\n\nIt does not hurt them. It is worse-mannered than that. It gives each one a thought that will not close: a ledger that lies and says so, a round that is never the last, a catalogue that must list itself.\n\nStaff and prisoners alike. They write it down. They cannot stop. You will have found some of the books on your way here. Do not read them for longer than you need.\n\nThe ones who finished writing are not anywhere.",
                    Right = "WHAT WAS DONE.\n\nThe lifts were cut and the upper stair was sealed, with everyone still inside, so that it could not follow anyone out. That order came from above and was not explained to us.\n\nThe guns on the ceilings were ours. They were set to fire on anything that moved. They do not seem to see it. They see us perfectly well.\n\nThe one way that was never sealed is the way the specimens were brought in. It is below this level, behind the coded door. Petrov has the number.",
                },
            },
        };

        Books["petrov"] = new Book
        {
            Title = "What I Know",
            Spreads = new[]
            {
                new BookSpread
                {
                    Left = "My name is Jack Petrov. I kept Wing C. I am the last one down here who still knows his own name, so I am writing down what is true, and only that.\n\nThis was a laboratory under a prison. We kept things. One of them got out and it is loose in the building now. You will not see it. Nobody has. You will see what it does: the doors, the halls, the books.\n\nThe footsteps are not it. The one that runs across the hall is not it. I do not know what they are. They were not here before.",
                    Sketch = "cells",
                },
                new BookSpread
                {
                    Left = "WHAT I HAVE LEARNED.\n\nIt counts. The howling is the count. When the howls come close together it has got to you in the count, and you should not be where you were.\n\nIt does not open anything that needs a number. It closes doors; it has never worked a lock. That is why I put a number on the door below.\n\nDo not read the books for long. I wrote one of them. I do not remember which.",
                    Right = "HOW TO LEAVE.\n\nUp is sealed. They sealed it on us. Do not waste your rounds on the upper stair.\n\nThe way out is down: the way the specimens came in. It is past the coded door at the south end of this level.\n\nI did not write the number here, where it reads. I wrote it upstairs on \u221212 and left it in Evidence, and I drew an arrow in the armoury for whoever came after me.\n\n[i]If you are reading this, you are who came after me. Go down. Do not count anything on the way.[/i]",
                },
            },
        };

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
