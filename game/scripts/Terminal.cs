using System;
using System.Collections.Generic;
using Godot;

namespace Nothing;

/// <summary>Something wrong with the file, and the line it was found on (0: nowhere in particular).</summary>
public sealed class ScriptError : Exception
{
    public readonly int Line;
    public ScriptError(int line, string message) : base(message) { Line = line; }
}

/// <summary>
/// The door to -16 has no pad. It is held by a file on the computer beside it, and it opens when the method
/// Locked() in that file answers false. This is the machine that reads the file: enough of C# to be honest
/// about it (fields, methods, if, while, return, the usual operators), so that any change which really does
/// make Locked() answer false opens the door, and not only the one somebody had in mind.
/// </summary>
public static class DoorScript
{
    public const string FileName = "door16.cs";

    public const string Original =
@"// door16.cs
// The door to -16.                         J. Petrov
//
// The door reads this file every time it is asked to open,
// and does what Locked() tells it. I have shut it in more
// than one place, in case something down here learns to read.

class Door
{
    const int Staff = 17;        // people on this level when I shut it
    int left = 17;               // people who have left since
    int howls = 18;              // the last count I took
    bool itIsLoose = true;       // it is. Leave this alone. The door checks.
    string word = ""please"";

    bool Empty()
    {
        return Staff - left == 0;
    }

    bool Quiet()
    {
        if (howls < 14)
        {
            return true;
        }
        return false;
    }

    bool Tampered()
    {
        // anybody who says it is not loose has been at this file
        return itIsLoose == false;
    }

    bool Locked()
    {
        if (Tampered())
        {
            return true;
        }
        if (Empty() && Quiet() || word != ""please"")
        {
            return false;
        }
        return true;
    }
}
";

    /// <summary>Ran: the file made sense and Locked() gave an answer. Otherwise Line and Message say what stopped it.</summary>
    public readonly record struct Verdict(bool Ran, bool Locked, int Line, string Message);

    public static Verdict Ask(string source)
    {
        try
        {
            var file = new Parser(Lex(source.Replace("\r", ""))).File();
            return new Verdict(true, new Machine(file).Locked(), 0, "");
        }
        catch (ScriptError e)
        {
            return new Verdict(false, true, e.Line, e.Message);
        }
    }

    /// <summary>What a file answered when it was asked for one of its methods by name.</summary>
    public readonly record struct Answer(bool Ran, object Value, int Line, string Message);

    /// <summary>The same machine, asked for some other method: `type` is what it has to give back (int, bool or string).</summary>
    public static Answer AskFor(string source, string method, string type)
    {
        try
        {
            var file = new Parser(Lex(source.Replace("\r", ""))).File();
            return new Answer(true, new Machine(file).AskFor(method, type), 0, "");
        }
        catch (ScriptError e)
        {
            return new Answer(false, null, e.Line, e.Message);
        }
    }

    // ------------------------------------------------------------------ words
    enum T { Name, Number, Text, Sym, End }
    readonly record struct Tok(T Kind, string Text, int Line);

    static readonly string[] Pairs = { "==", "!=", "<=", ">=", "&&", "||", "++", "--", "+=", "-=" };

    static List<Tok> Lex(string s)
    {
        var list = new List<Tok>();
        int i = 0, line = 1;
        while (i < s.Length)
        {
            char c = s[i];
            if (c == '\n') { line++; i++; continue; }
            if (char.IsWhiteSpace(c)) { i++; continue; }
            if (c == '/' && i + 1 < s.Length && s[i + 1] == '/')
            {
                while (i < s.Length && s[i] != '\n') i++;
                continue;
            }
            if (c == '/' && i + 1 < s.Length && s[i + 1] == '*')
            {
                int from = line;
                i += 2;
                while (i + 1 < s.Length && !(s[i] == '*' && s[i + 1] == '/'))
                {
                    if (s[i] == '\n') line++;
                    i++;
                }
                if (i + 1 >= s.Length) throw new ScriptError(from, "A note is opened here with /* and never closed with */");
                i += 2;
                continue;
            }
            if (char.IsLetter(c) || c == '_')
            {
                int a = i;
                while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '_')) i++;
                list.Add(new Tok(T.Name, s[a..i], line));
                continue;
            }
            if (char.IsDigit(c))
            {
                int a = i;
                while (i < s.Length && char.IsDigit(s[i])) i++;
                if (i < s.Length && (char.IsLetter(s[i]) || s[i] == '.' || s[i] == '_')) throw new ScriptError(line, "It wants whole numbers, written with figures and nothing else.");
                if (i - a > 9) throw new ScriptError(line, "That number is too big to go in an int.");
                list.Add(new Tok(T.Number, s[a..i], line));
                continue;
            }
            if (c == '"')
            {
                int a = ++i;
                while (i < s.Length && s[i] != '"' && s[i] != '\n') i++;
                if (i >= s.Length || s[i] != '"') throw new ScriptError(line, "Quotation marks are opened on this line and never closed.");
                list.Add(new Tok(T.Text, s[a..i], line));
                i++;
                continue;
            }
            string two = i + 1 < s.Length ? s.Substring(i, 2) : "";
            if (Array.IndexOf(Pairs, two) >= 0)
            {
                list.Add(new Tok(T.Sym, two, line));
                i += 2;
                continue;
            }
            if ("{}();,=<>+-*/%!".Contains(c))
            {
                list.Add(new Tok(T.Sym, c.ToString(), line));
                i++;
                continue;
            }
            throw new ScriptError(line, c == '&' || c == '|' ? $"One {c} on its own means nothing to it. It wants {c}{c}." : $"It does not know what to make of  {c}");
        }
        list.Add(new Tok(T.End, "", line));
        return list;
    }

    // ------------------------------------------------------------------ what the file says
    abstract class Expr { public int Line; }
    sealed class Lit : Expr { public object Value; }
    sealed class Ref : Expr { public string Name; }
    sealed class Call : Expr { public string Name; public List<Expr> Args = new(); }
    sealed class Un : Expr { public string Op; public Expr E; }
    sealed class Bin : Expr { public string Op; public Expr L, R; }

    abstract class Stmt { public int Line; }
    sealed class Block : Stmt { public List<Stmt> Body = new(); }
    sealed class If : Stmt { public Expr Cond; public Stmt Then, Else; }
    sealed class While : Stmt { public Expr Cond; public Stmt Body; }
    sealed class Ret : Stmt { public Expr Value; }
    sealed class Local : Stmt { public string Type, Name; public Expr Init; }
    sealed class Set : Stmt { public string Name, Op; public Expr Value; }
    sealed class Do : Stmt { public Expr E; }

    sealed class Field { public string Type, Name; public Expr Init; public bool Const; public int Line; }
    sealed class Method { public string Type, Name; public List<(string type, string name)> Params = new(); public Block Body; public int Line; }
    sealed class SourceFile { public List<Field> Fields = new(); public List<Method> Methods = new(); }

    static readonly HashSet<string> Types = new() { "int", "bool", "string", "void" };
    static readonly HashSet<string> Beyond = new()
    {
        "for", "foreach", "do", "switch", "case", "new", "class", "try", "catch", "throw", "break", "continue", "goto", "this", "null", "using", "namespace",
    };
    static readonly HashSet<string> Reserved = new()
    {
        "int", "bool", "string", "void", "var", "if", "else", "while", "return", "true", "false", "const", "static", "public", "private", "readonly",
    };

    sealed class Parser
    {
        readonly List<Tok> _t;
        int _i;

        public Parser(List<Tok> tokens) { _t = tokens; }

        Tok Here => _t[_i];
        Tok Before => _t[Math.Max(0, _i - 1)];
        bool Is(string sym) => Here.Kind == T.Sym && Here.Text == sym;
        bool IsWord(string word) => Here.Kind == T.Name && Here.Text == word;
        static string Shown(Tok t) => t.Kind == T.End ? "the end of the file" : t.Kind == T.Text ? $"\"{t.Text}\"" : t.Text;

        bool Take(string sym)
        {
            if (!Is(sym)) return false;
            _i++;
            return true;
        }

        void Expect(string sym)
        {
            if (Take(sym)) return;
            if (sym == ";") throw new ScriptError(Before.Line, "There should be a ; at the end of this.");
            if (Is("=") && sym == ")") throw new ScriptError(Here.Line, "One = puts a value in a box. To ask whether two things are equal it wants ==");
            throw new ScriptError(Here.Line, $"It expected  {sym}  here, and found  {Shown(Here)}");
        }

        string Name(string what)
        {
            if (Here.Kind != T.Name) throw new ScriptError(Here.Line, $"It expected {what} here, and found  {Shown(Here)}");
            if (Reserved.Contains(Here.Text) || Beyond.Contains(Here.Text)) throw new ScriptError(Here.Line, $"'{Here.Text}' is a word of its own. It cannot be used as {what}.");
            return _t[_i++].Text;
        }

        string Type(bool allowVoid)
        {
            if (Here.Kind != T.Name || !Types.Contains(Here.Text) || (!allowVoid && Here.Text == "void"))
                throw new ScriptError(Here.Line, $"It expected a kind of thing here (int, bool or string) and found  {Shown(Here)}");
            return _t[_i++].Text;
        }

        public SourceFile File()
        {
            while (IsWord("public") || IsWord("internal") || IsWord("static") || IsWord("sealed") || IsWord("partial")) _i++;
            if (!IsWord("class")) throw new ScriptError(Here.Line, $"It expects the file to begin with  class  and finds  {Shown(Here)}");
            _i++;
            if (Here.Kind != T.Name) throw new ScriptError(Here.Line, "The class has no name.");
            _i++;
            Expect("{");
            var file = new SourceFile();
            while (!Is("}"))
            {
                if (Here.Kind == T.End) throw new ScriptError(Here.Line, "The class is opened with { and never closed with }");
                Member(file);
            }
            _i++;
            if (Here.Kind != T.End) throw new ScriptError(Here.Line, $"The class has ended, and after it there is still  {Shown(Here)}  Count the braces.");
            return file;
        }

        void Member(SourceFile file)
        {
            int line = Here.Line;
            bool constant = false;
            while (Here.Kind == T.Name && Here.Text is "public" or "private" or "protected" or "internal" or "static" or "readonly" or "const")
            {
                constant |= Here.Text == "const";
                _i++;
            }
            string type = Type(true);
            string name = Name("a name");
            if (Take("("))
            {
                var m = new Method { Type = type, Name = name, Line = line };
                while (!Is(")"))
                {
                    if (m.Params.Count > 0) Expect(",");
                    string pt = Type(false);
                    m.Params.Add((pt, Name("a name")));
                }
                _i++;
                if (!Is("{")) throw new ScriptError(Here.Line, $"{name}() should be followed by a {{ and what it does.");
                m.Body = BlockOf();
                file.Methods.Add(m);
                return;
            }
            if (type == "void") throw new ScriptError(line, "A box cannot be made to hold void. void is for methods that give no answer.");
            var f = new Field { Type = type, Name = name, Const = constant, Line = line };
            if (Take("=")) f.Init = Expression();
            else if (constant) throw new ScriptError(line, $"'{name}' is const, so it must be given its value where it is made.");
            Expect(";");
            file.Fields.Add(f);
        }

        Block BlockOf()
        {
            var b = new Block { Line = Here.Line };
            Expect("{");
            while (!Is("}"))
            {
                if (Here.Kind == T.End) throw new ScriptError(b.Line, "A { is opened here and never closed with }");
                b.Body.Add(Statement());
            }
            _i++;
            return b;
        }

        Stmt Statement()
        {
            int line = Here.Line;
            if (Is("{")) return BlockOf();
            if (Is(";")) { _i++; return new Block { Line = line }; }
            if (Here.Kind == T.Name)
            {
                string w = Here.Text;
                if (w == "if" || w == "while")
                {
                    _i++;
                    Expect("(");
                    var cond = Expression();
                    Expect(")");
                    if (Is(";")) throw new ScriptError(line, $"There is a ; straight after the brackets of this {w}, which ends it before it has done anything.");
                    var body = Statement();
                    if (w == "while") return new While { Line = line, Cond = cond, Body = body };
                    var s = new If { Line = line, Cond = cond, Then = body };
                    if (IsWord("else"))
                    {
                        _i++;
                        s.Else = Statement();
                    }
                    return s;
                }
                if (w == "else") throw new ScriptError(line, "There is an else here with no if before it.");
                if (w == "return")
                {
                    _i++;
                    var r = new Ret { Line = line };
                    if (!Is(";")) r.Value = Expression();
                    Expect(";");
                    return r;
                }
                if (Beyond.Contains(w)) throw new ScriptError(line, $"It does not understand '{w}'. It was not built by a patient man.");
                var next = _t[_i + 1];
                if ((Types.Contains(w) || w == "var" || w == "const") && next.Kind == T.Name)
                {
                    if (w == "const") _i++;
                    string type = IsWord("var") ? _t[_i++].Text : Type(false);
                    var l = new Local { Line = line, Type = type, Name = Name("a name") };
                    if (Take("=")) l.Init = Expression();
                    else if (type == "var") throw new ScriptError(line, "var has to be given a value, so that it knows what kind of box to make.");
                    Expect(";");
                    return l;
                }
                if (next.Kind == T.Sym && next.Text is "=" or "+=" or "-=" or "++" or "--")
                {
                    var set = new Set { Line = line, Name = Name("a name"), Op = _t[_i++].Text };
                    if (set.Op is "=" or "+=" or "-=") set.Value = Expression();
                    Expect(";");
                    return set;
                }
            }
            var d = new Do { Line = line, E = Expression() };
            Expect(";");
            return d;
        }

        Expr Expression() => Level(0);

        static readonly string[][] Tiers =
        {
            new[] { "||" }, new[] { "&&" }, new[] { "==", "!=" }, new[] { "<", ">", "<=", ">=" }, new[] { "+", "-" }, new[] { "*", "/", "%" },
        };

        Expr Level(int tier)
        {
            if (tier == Tiers.Length) return Unary();
            var left = Level(tier + 1);
            while (Here.Kind == T.Sym && Array.IndexOf(Tiers[tier], Here.Text) >= 0)
            {
                var op = _t[_i++];
                left = new Bin { Line = op.Line, Op = op.Text, L = left, R = Level(tier + 1) };
            }
            return left;
        }

        Expr Unary()
        {
            if (Is("!") || Is("-"))
            {
                var op = _t[_i++];
                return new Un { Line = op.Line, Op = op.Text, E = Unary() };
            }
            var t = Here;
            if (t.Kind == T.Number) { _i++; return new Lit { Line = t.Line, Value = int.Parse(t.Text) }; }
            if (t.Kind == T.Text) { _i++; return new Lit { Line = t.Line, Value = t.Text }; }
            if (Take("("))
            {
                var e = Expression();
                Expect(")");
                return e;
            }
            if (t.Kind == T.Name)
            {
                if (t.Text == "true" || t.Text == "false") { _i++; return new Lit { Line = t.Line, Value = t.Text == "true" }; }
                if (Beyond.Contains(t.Text)) throw new ScriptError(t.Line, $"It does not understand '{t.Text}'. It was not built by a patient man.");
                if (Reserved.Contains(t.Text)) throw new ScriptError(t.Line, $"It expected a value here, and found the word  {t.Text}");
                _i++;
                if (!Take("(")) return new Ref { Line = t.Line, Name = t.Text };
                var call = new Call { Line = t.Line, Name = t.Text };
                while (!Is(")"))
                {
                    if (call.Args.Count > 0) Expect(",");
                    call.Args.Add(Expression());
                }
                _i++;
                return call;
            }
            throw new ScriptError(t.Kind == T.End ? Before.Line : t.Line, $"It expected a value here, and found  {Shown(t)}");
        }
    }

    // ------------------------------------------------------------------ doing what it says
    sealed class Box { public string Type; public object Value; public bool Const; }

    sealed class Frame
    {
        public readonly List<Dictionary<string, Box>> Scopes = new() { new Dictionary<string, Box>() };
        public object Answer;
    }

    sealed class Machine
    {
        const int Patience = 60000, Depth = 48;
        readonly Dictionary<string, Box> _fields = new();
        readonly Dictionary<string, Method> _methods = new();
        int _steps, _depth;

        static string Kind(object v) => v is int ? "int" : v is bool ? "bool" : v is string ? "string" : "void";
        static string A(object v) => v is int ? "a number" : v is bool ? "a true-or-false" : v is string ? "a piece of writing" : "nothing at all";
        static string A(string type) => type == "int" ? "a number (int)" : type == "bool" ? "a true-or-false (bool)" : type == "string" ? "writing (string)" : "nothing (void)";
        static object Blank(string type) => type == "int" ? 0 : type == "bool" ? false : "";

        public Machine(SourceFile file)
        {
            foreach (var m in file.Methods)
            {
                if (_methods.ContainsKey(m.Name)) throw new ScriptError(m.Line, $"There are two methods called {m.Name}(). It cannot tell which is meant.");
                _methods[m.Name] = m;
            }
            var none = new Frame();
            foreach (var f in file.Fields)
            {
                if (_fields.ContainsKey(f.Name) || _methods.ContainsKey(f.Name)) throw new ScriptError(f.Line, $"There are two things called '{f.Name}'. It cannot tell which is meant.");
                object v = f.Init != null ? Value(f.Init, none) : Blank(f.Type);
                if (Kind(v) != f.Type) throw new ScriptError(f.Line, $"'{f.Name}' is a box for {A(f.Type)}, and this puts {A(v)} in it.");
                _fields[f.Name] = new Box { Type = f.Type, Value = v, Const = f.Const };
            }
        }

        public bool Locked()
        {
            if (!_methods.TryGetValue("Locked", out var m))
                throw new ScriptError(0, "The door asks the file for  bool Locked()  and there is no such method in it. Capitals matter.");
            if (m.Type != "bool" || m.Params.Count != 0)
                throw new ScriptError(m.Line, "The door asks for  bool Locked()  with nothing in the brackets. This is something else by the same name.");
            return (bool)Invoke(m, new List<object>(), m.Line);
        }

        public object AskFor(string name, string type)
        {
            if (!_methods.TryGetValue(name, out var m))
                throw new ScriptError(0, $"The service asks the file for  {type} {name}()  and there is no such method in it. Capitals matter.");
            if (m.Type != type || m.Params.Count != 0)
                throw new ScriptError(m.Line, $"The service asks for  {type} {name}()  with nothing in the brackets. This is something else by the same name.");
            return Invoke(m, new List<object>(), m.Line);
        }

        void Tick(int line)
        {
            if (++_steps > Patience) throw new ScriptError(line, "It thought about this for a very long time and gave up. Something here goes round for ever.");
        }

        object Invoke(Method m, List<object> args, int line)
        {
            if (++_depth > Depth) throw new ScriptError(line, $"{m.Name}() ends up asking itself, and that asks itself, and it has run out of room to keep count.");
            var frame = new Frame();
            for (int i = 0; i < m.Params.Count; i++)
            {
                if (Kind(args[i]) != m.Params[i].type) throw new ScriptError(line, $"{m.Name}() wants {A(m.Params[i].type)} there, and is handed {A(args[i])}.");
                frame.Scopes[0][m.Params[i].name] = new Box { Type = m.Params[i].type, Value = args[i] };
            }
            bool answered = Run(m.Body, frame, m);
            _depth--;
            if (m.Type == "void") return null;
            if (!answered) throw new ScriptError(m.Line, $"{m.Name}() can get to its last brace without ever giving an answer. It needs a return it cannot miss.");
            return frame.Answer;
        }

        Box Find(string name, Frame frame)
        {
            for (int i = frame.Scopes.Count - 1; i >= 0; i--)
                if (frame.Scopes[i].TryGetValue(name, out var b)) return b;
            return _fields.TryGetValue(name, out var f) ? f : null;
        }

        /// <summary>True when a return was reached.</summary>
        bool Run(Stmt s, Frame frame, Method m)
        {
            Tick(s.Line);
            switch (s)
            {
                case Block b:
                    frame.Scopes.Add(new Dictionary<string, Box>());
                    try
                    {
                        foreach (var inner in b.Body)
                            if (Run(inner, frame, m)) return true;
                    }
                    finally { frame.Scopes.RemoveAt(frame.Scopes.Count - 1); }
                    return false;
                case If i:
                    if (Truth(i.Cond, frame, "if")) return Run(i.Then, frame, m);
                    return i.Else != null && Run(i.Else, frame, m);
                case While w:
                    while (Truth(w.Cond, frame, "while"))
                    {
                        Tick(w.Line);
                        if (Run(w.Body, frame, m)) return true;
                    }
                    return false;
                case Ret r:
                    if (m.Type == "void")
                    {
                        if (r.Value != null) throw new ScriptError(r.Line, $"{m.Name}() is void: it gives no answer, and this return tries to hand one back.");
                        return true;
                    }
                    if (r.Value == null) throw new ScriptError(r.Line, $"{m.Name}() has to answer with {A(m.Type)}, and this return hands back nothing.");
                    frame.Answer = Value(r.Value, frame);
                    if (Kind(frame.Answer) != m.Type) throw new ScriptError(r.Line, $"{m.Name}() has to answer with {A(m.Type)}, and this hands back {A(frame.Answer)}.");
                    return true;
                case Local l:
                {
                    var scope = frame.Scopes[^1];
                    if (Find(l.Name, frame) != null && !_fields.ContainsKey(l.Name) || scope.ContainsKey(l.Name))
                        throw new ScriptError(l.Line, $"There is already something called '{l.Name}' here.");
                    object v = l.Init != null ? Value(l.Init, frame) : Blank(l.Type);
                    string type = l.Type == "var" ? Kind(v) : l.Type;
                    if (Kind(v) != type) throw new ScriptError(l.Line, $"'{l.Name}' is a box for {A(type)}, and this puts {A(v)} in it.");
                    scope[l.Name] = new Box { Type = type, Value = v };
                    return false;
                }
                case Set set:
                {
                    var box = Find(set.Name, frame);
                    if (box == null) throw new ScriptError(set.Line, Unknown(set.Name));
                    if (box.Const) throw new ScriptError(set.Line, $"'{set.Name}' is const. Nothing in the file may change it while the file is running.");
                    object v;
                    if (set.Op == "=") v = Value(set.Value, frame);
                    else
                    {
                        object by = set.Op is "++" or "--" ? 1 : Value(set.Value, frame);
                        v = Sum(set.Op[0].ToString(), box.Value, by, set.Line);
                    }
                    if (Kind(v) != box.Type) throw new ScriptError(set.Line, $"'{set.Name}' is a box for {A(box.Type)}, and this puts {A(v)} in it.");
                    box.Value = v;
                    return false;
                }
                case Do d:
                    if (d.E is not Call) throw new ScriptError(d.Line, "This line works something out and then does nothing with the answer.");
                    Value(d.E, frame, true);
                    return false;
            }
            return false;
        }

        bool Truth(Expr e, Frame frame, string word)
        {
            object v = Value(e, frame);
            if (v is bool b) return b;
            throw new ScriptError(e.Line, $"What is in the brackets of an {word} has to come out true or false. This comes out as {A(v)}.".Replace("an while", "a while"));
        }

        string Unknown(string name)
        {
            if (_methods.ContainsKey(name)) return $"{name} is a method. To ask it, it wants the brackets:  {name}()";
            foreach (string known in _fields.Keys)
                if (string.Equals(known, name, StringComparison.OrdinalIgnoreCase)) return $"There is nothing called '{name}'. There is a '{known}'. Capitals matter.";
            return name is "True" or "False" ? $"There is nothing called '{name}'. It is written  {name.ToLower()}  with no capital." : $"There is nothing called '{name}' in the file.";
        }

        object Sum(string op, object a, object b, int line)
        {
            if (op == "+" && (a is string || b is string) && a != null && b != null) return (a is bool x ? (x ? "True" : "False") : a.ToString()) + (b is bool y ? (y ? "True" : "False") : b.ToString());
            if (a is not int l || b is not int r) throw new ScriptError(line, $"{op}  is for numbers. Here it has {A(a)} on one side and {A(b)} on the other.");
            switch (op)
            {
                case "+": return unchecked(l + r);
                case "-": return unchecked(l - r);
                case "*": return unchecked(l * r);
            }
            if (r == 0) throw new ScriptError(line, "This divides by nought. It will not.");
            return op == "/" ? l / r : l % r;
        }

        object Value(Expr e, Frame frame, bool alone = false)
        {
            Tick(e.Line);
            switch (e)
            {
                case Lit lit:
                    return lit.Value;
                case Ref r:
                    return (Find(r.Name, frame) ?? throw new ScriptError(r.Line, Unknown(r.Name))).Value;
                case Call c:
                {
                    if (!_methods.TryGetValue(c.Name, out var m))
                    {
                        if (Find(c.Name, frame) != null) throw new ScriptError(c.Line, $"'{c.Name}' is a box and not a method. It does not take brackets.");
                        foreach (string known in _methods.Keys)
                            if (string.Equals(known, c.Name, StringComparison.OrdinalIgnoreCase)) throw new ScriptError(c.Line, $"There is no method called {c.Name}(). There is a {known}(). Capitals matter.");
                        throw new ScriptError(c.Line, $"There is no method called {c.Name}() in the file.");
                    }
                    if (c.Args.Count != m.Params.Count) throw new ScriptError(c.Line, $"{m.Name}() takes {m.Params.Count} thing{(m.Params.Count == 1 ? "" : "s")} in its brackets, and here it is given {c.Args.Count}.");
                    var args = new List<object>();
                    foreach (var a in c.Args) args.Add(Value(a, frame));
                    object v = Invoke(m, args, c.Line);
                    if (v == null && !alone) throw new ScriptError(c.Line, $"{m.Name}() is void: it gives no answer, and this line wants one from it.");
                    return v;
                }
                case Un u:
                {
                    object v = Value(u.E, frame);
                    if (u.Op == "!") return v is bool b ? !b : throw new ScriptError(u.Line, $"!  turns true into false and back. It cannot be put in front of {A(v)}.");
                    return v is int n ? unchecked(-n) : throw new ScriptError(u.Line, $"-  cannot be put in front of {A(v)}.");
                }
                case Bin b:
                {
                    if (b.Op is "&&" or "||")
                    {
                        object first = Value(b.L, frame);
                        if (first is not bool lb) throw new ScriptError(b.Line, $"{b.Op}  joins two true-or-false things. On its left here is {A(first)}.");
                        if (b.Op == "&&" ? !lb : lb) return lb;   // the other side is not looked at: it could not change the answer
                        object second = Value(b.R, frame);
                        if (second is not bool rb) throw new ScriptError(b.Line, $"{b.Op}  joins two true-or-false things. On its right here is {A(second)}.");
                        return rb;
                    }
                    object x = Value(b.L, frame), y = Value(b.R, frame);
                    if (b.Op is "==" or "!=")
                    {
                        if (Kind(x) != Kind(y) || x == null) throw new ScriptError(b.Line, $"{b.Op}  compares two things of the same kind. Here it has {A(x)} and {A(y)}.");
                        return x.Equals(y) == (b.Op == "==");
                    }
                    if (b.Op is "<" or ">" or "<=" or ">=")
                    {
                        if (x is not int l || y is not int r) throw new ScriptError(b.Line, $"{b.Op}  compares two numbers. Here it has {A(x)} and {A(y)}.");
                        return b.Op switch { "<" => l < r, ">" => l > r, "<=" => l <= r, _ => l >= r };
                    }
                    return Sum(b.Op, x, y, b.Line);
                }
            }
            throw new ScriptError(e.Line, "It does not know what this is.");
        }
    }
}

/// <summary>
/// The computer itself, in the recess beside the door: the Blender-built bench, box, monitor and keyboard,
/// with the top of the file showing on the glass. It has been left on.
/// </summary>
public partial class Terminal : Node3D, IInteractable
{
    public static readonly Vector3I Cell = new(1, 11, Odd.Level);
    const int Columns = 33, Rows = 11;

    public uint Layer = 512;
    Label3D _glass;
    OmniLight3D _glow;
    string _shown;
    float _age;

    public string Prompt => "Use the computer";

    public static Font Mono => new SystemFont { FontNames = new[] { "Consolas", "Cascadia Mono", "Lucida Console", "Menlo", "Courier New", "Liberation Mono", "monospace" } };

    public override void _Ready()
    {
        var model = Kit.Make("terminal");
        model.Layers = Layer;
        // the glass is dark, so that what is written on it can be read from the corner
        int glass = Kit.SurfaceOf("terminal", "screen");
        if (glass >= 0)
            model.SetSurfaceOverrideMaterial(glass, new StandardMaterial3D
            {
                AlbedoColor = new Color(0.002f, 0.006f, 0.003f), Roughness = 0.12f, EmissionEnabled = true,
                Emission = new Color(0.02f, 0.10f, 0.045f), EmissionEnergyMultiplier = 1f,
            });
        AddChild(model);
        _glass = new Label3D
        {
            Font = Mono, FontSize = 32, PixelSize = 0.00048f, OutlineSize = 0, Shaded = false, DoubleSided = false,
            Modulate = new Color(0.40f, 1.0f, 0.55f), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Position = new Vector3(0, 1.222f, 0.4165f), Layers = Layer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
        };
        AddChild(_glass);
        _glow = new OmniLight3D
        {
            Position = new Vector3(0, 1.3f, 0.95f), LightColor = new Color(0.35f, 1.0f, 0.50f), LightEnergy = 0.26f, OmniRange = 4.2f,
            OmniAttenuation = 1.4f, LightCullMask = Layer | World.HandLayer, ShadowEnabled = false,
        };
        AddChild(_glow);
        var body = new InteractBody { Target = this, CollisionLayer = 3 };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.1f, 1.42f, 0.72f) }, Position = new Vector3(0, 0.71f, 0.36f) });
        AddChild(body);
        AddChild(new AudioStreamPlayer3D
        {
            Stream = Sfx.Loop("buzz_loop"), VolumeDb = -20f, PitchScale = 1.9f, UnitSize = 2.0f, MaxDistance = 12f, Bus = "World",
            Position = new Vector3(0, 1.0f, 0.3f), Autoplay = true,
        });
    }

    public override void _Process(double delta)
    {
        _age += (float)delta;
        // an old tube: it is never quite steady
        _glow.LightEnergy = 0.26f + 0.03f * Mathf.Sin(_age * 37f) + 0.02f * Mathf.Sin(_age * 5.3f);
        string source = World.I?.Script;
        if (source == null || ReferenceEquals(source, _shown)) return;
        _shown = source;
        var lines = source.Replace("\r", "").Replace("\t", "    ").Split('\n');
        var text = new System.Text.StringBuilder();
        for (int i = 0; i < Rows; i++)
        {
            string line = i < lines.Length ? lines[i] : "";
            text.Append((line.Length > Columns ? line[..Columns] : line).PadRight(Columns));
            if (i < Rows - 1) text.Append('\n');
        }
        _glass.Text = text.ToString();
    }

    public void Interact(Player player) => Game.Main.OpenComputer();
}

/// <summary>The screen, close up: the file, which can be typed into, and under it whatever the machine has to say.</summary>
public partial class TerminalView : Control
{
    static readonly Color Green = new(0.42f, 0.95f, 0.55f), Dim = new(0.22f, 0.50f, 0.30f), Red = new(1.0f, 0.38f, 0.28f);
    CodeEdit _edit;
    Label _says, _name, _keys;
    /// <summary>It is showing lasers.cs, on the workstation in the computer room, and not the file of the door.</summary>
    public bool Lasers => Mode == 1;
    /// <summary>Which file it has open: 0 the door of -15, 1 lasers.cs on -17, 2 CRUC on -21, 3 the laptop and one of the doors of -22.</summary>
    public int Mode;
    public const int DoorFile = 0, LaserFile = 1, CrucFile = 2, StaffFile = 3, PowerFile = 4, GridFile = 5, LastFile = 6, LiftFile = 7;
    static int LastDoor => World.I.LastEditing;
    int Door => World.I.Linked;
    float _done = -1;
    int _marked = -1;

    public override void _Ready()
    {
        var mono = Terminal.Mono;
        AddChild(Fill(new ColorRect { Color = new Color(0, 0, 0, 0.88f), MouseFilter = MouseFilterEnum.Ignore }, 0, 0, 1, 1));
        // the casing, and the glass set into it
        AddChild(Fill(new Panel { MouseFilter = MouseFilterEnum.Ignore }, 0.12f, 0.045f, 0.88f, 0.925f, new StyleBoxFlat
        {
            BgColor = new Color(0.20f, 0.19f, 0.155f), CornerRadiusTopLeft = 22, CornerRadiusTopRight = 22, CornerRadiusBottomLeft = 22, CornerRadiusBottomRight = 22,
            BorderColor = new Color(0.11f, 0.105f, 0.085f), BorderWidthBottom = 10, BorderWidthLeft = 3, BorderWidthRight = 3, BorderWidthTop = 2,
        }));
        AddChild(Fill(new Panel { MouseFilter = MouseFilterEnum.Ignore }, 0.14f, 0.075f, 0.86f, 0.885f, new StyleBoxFlat
        {
            BgColor = new Color(0.006f, 0.022f, 0.012f), CornerRadiusTopLeft = 14, CornerRadiusTopRight = 14, CornerRadiusBottomLeft = 14, CornerRadiusBottomRight = 14,
            BorderColor = new Color(0.02f, 0.02f, 0.018f), BorderWidthBottom = 4, BorderWidthLeft = 4, BorderWidthRight = 4, BorderWidthTop = 4,
        }));

        _name = Fill(new Label { Text = DoorScript.FileName, MouseFilter = MouseFilterEnum.Ignore }, 0.155f, 0.088f, 0.845f, 0.125f);
        _name.AddThemeFontOverride("font", mono);
        _name.AddThemeFontSizeOverride("font_size", 17);
        _name.AddThemeColorOverride("font_color", Dim);
        AddChild(_name);

        var words = new CodeHighlighter { NumberColor = new Color(0.95f, 0.85f, 0.45f), SymbolColor = Green, FunctionColor = new Color(0.62f, 1.0f, 0.86f), MemberVariableColor = Green };
        foreach (string w in new[] { "class", "const", "int", "bool", "string", "void", "if", "else", "while", "return", "true", "false", "var" })
            words.AddKeywordColor(w, new Color(0.55f, 0.80f, 1.0f));
        words.AddColorRegion("//", "", Dim, true);
        words.AddColorRegion("\"", "\"", new Color(0.95f, 0.70f, 0.45f));

        _edit = Fill(new CodeEdit
        {
            GuttersDrawLineNumbers = true, IndentUseSpaces = true, IndentSize = 4, ContextMenuEnabled = false, HighlightCurrentLine = true,
            CaretBlink = true, SyntaxHighlighter = words, AutoBraceCompletionEnabled = false, ScrollPastEndOfFile = false, DrawTabs = false,
            WrapMode = TextEdit.LineWrappingMode.None,
        }, 0.15f, 0.130f, 0.85f, 0.745f);
        _edit.AddThemeFontOverride("font", mono);
        _edit.AddThemeFontSizeOverride("font_size", 18);
        _edit.AddThemeColorOverride("font_color", Green);
        _edit.AddThemeColorOverride("font_readonly_color", Green);
        _edit.AddThemeColorOverride("background_color", new Color(0, 0, 0, 0));
        _edit.AddThemeColorOverride("caret_color", new Color(0.7f, 1f, 0.75f));
        _edit.AddThemeColorOverride("selection_color", new Color(0.12f, 0.38f, 0.20f));
        _edit.AddThemeColorOverride("current_line_color", new Color(0.10f, 0.30f, 0.16f, 0.35f));
        _edit.AddThemeColorOverride("line_number_color", Dim);
        var bare = new StyleBoxEmpty();
        _edit.AddThemeStyleboxOverride("normal", bare);
        _edit.AddThemeStyleboxOverride("focus", bare);
        _edit.AddThemeStyleboxOverride("read_only", bare);
        _edit.TextChanged += Unmark;
        AddChild(_edit);

        _says = Fill(new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, VerticalAlignment = VerticalAlignment.Top, MouseFilter = MouseFilterEnum.Ignore }, 0.155f, 0.762f, 0.845f, 0.875f);
        _says.AddThemeFontOverride("font", mono);
        _says.AddThemeFontSizeOverride("font_size", 17);
        AddChild(_says);

        var keys = _keys = Fill(new Label
        {
            Text = "F5   ask the door      \u00b7      F8   put the file back as he left it      \u00b7      Esc   step back",
            HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore,
        }, 0, 0.94f, 1, 0.985f);
        keys.AddThemeFontOverride("font", Hud.Serif);
        keys.AddThemeFontSizeOverride("font_size", 16);
        keys.AddThemeColorOverride("font_color", new Color(0.55f, 0.57f, 0.52f));
        AddChild(keys);
    }

    static TControl Fill<TControl>(TControl c, float l, float t, float r, float b, StyleBox box = null) where TControl : Control
    {
        c.AnchorLeft = l;
        c.AnchorTop = t;
        c.AnchorRight = r;
        c.AnchorBottom = b;
        c.OffsetLeft = c.OffsetTop = c.OffsetRight = c.OffsetBottom = 0;
        if (box != null) c.AddThemeStyleboxOverride("panel", box);
        return c;
    }

    void Say(string text, Color colour)
    {
        _says.Text = text;
        _says.AddThemeColorOverride("font_color", colour);
    }

    void Unmark()
    {
        if (_marked >= 0 && _marked < _edit.GetLineCount()) _edit.SetLineBackgroundColor(_marked, new Color(0, 0, 0, 0));
        _marked = -1;
    }

    public string Source
    {
        get => _edit.Text;
        set
        {
            Unmark();
            _edit.Text = value;
        }
    }

    public void Open(bool lasers) => Open(lasers ? LaserFile : DoorFile);

    public void Open(int mode = DoorFile)
    {
        _done = -1;
        Mode = mode;
        bool lasers = mode == LaserFile;
        _name.Text = lasers ? LaserScript.FileName + "      workstation 12  \u00b7  LASER BACKEND" : DoorScript.FileName;
        _keys.Text = lasers
            ? "F5   save, and restart the service      \u00b7      F8   put the file back as it was      \u00b7      Esc   step back"
            : "F5   ask the door      \u00b7      F8   put the file back as he left it      \u00b7      Esc   step back";
        Source = lasers ? World.I.LaserCode : World.I.Script;
        if (mode == CrucFile)
        {
            _name.Text = Cruc.FileName + "      CRUC  \u00b7  plant control, level \u221221";
            _keys.Text = "F5   save, and close the box on it      \u00b7      F8   put the file back as it was      \u00b7      Esc   step back";
            Source = World.I.CrucCode;
        }
        else if (mode == StaffFile)
        {
            bool onLedge = World.I.LaptopAt >= 0;
            _name.Text = Staff.FileName(Door) + (onLedge ? "      plugged in at the door" : "      by radio, from wherever you are standing");
            _keys.Text = "F5   save, and tell the door      \u00b7      F8   put the file back as it was" + (onLedge ? "      \u00b7      F9   unplug it and take it with you" : "") + "      \u00b7      Esc   step back";
            Source = World.I.EmpCode[Door] ?? Staff.Original(Door);
        }
        else if (mode == PowerFile)
        {
            _name.Text = Tall.PowerFile + "      CRUC  \u00b7  plant control, level \u221224";
            _keys.Text = "F5   save, and close the box on it      \u00b7      F8   put the file back as it was      \u00b7      Esc   step back";
            Source = World.I.PowerCode;
        }
        else if (mode == GridFile)
        {
            _name.Text = Tall.GridFile + "      CRUC  \u00b7  the grid, test hall, level \u221224";
            _keys.Text = "F5   save, and tell the grid      \u00b7      F8   put the file back as it was      \u00b7      Esc   step back";
            Source = World.I.GridCode;
        }
        else if (mode == LastFile)
        {
            _name.Text = Last.FileName(LastDoor) + "      plugged in at the door";
            _keys.Text = "F5   save, and tell the door      \u00b7      F8   put the file back as it was      \u00b7      Esc   step back";
            Source = World.I.LastCode[LastDoor / 2] ?? Last.Original(LastDoor);
        }
        else if (mode == LiftFile)
        {
            _name.Text = Last.LiftFile + "      CRUC  \u00b7  plant control, level \u221225";
            _keys.Text = "F5   save, and close the box on it      \u00b7      F8   put the file back as it was      \u00b7      Esc   step back";
            Source = World.I.LiftCode;
        }
        _edit.Editable = true;
        _edit.ClearUndoHistory();
        _edit.SetCaretLine(0);
        _edit.SetCaretColumn(0);
        if (mode == LastFile) Say(World.I.LastWorks(LastDoor) ? $"> Door {LastDoor + 1} opens for anyone. And for anything." : $"> Door {LastDoor + 1} opens for nobody.", Dim);
        else if (mode == LiftFile) Say("> The box is closed. " + LiftLines(), Dim);
        else if (mode == PowerFile) Say("> The box is closed. " + TallLines(), Dim);
        else if (mode == GridFile) Say(GridLine(), Dim);
        else if (mode == CrucFile) Say("> The box is closed. " + Lines(), Dim);
        else if (mode == StaffFile) Say((World.I.Emp & (1 << Door)) != 0 ? $"> Door {Door + 1} is not checking. It opens for anyone, and for anything." : $"> Door {Door + 1} is checking. It is shut.", Dim);
        else if (lasers) Say($"> Service running. StopAtEnd is {(World.I.LaserStops ? "true: a barrier that is sent stops at the far end" : "false: a barrier that is sent comes back")}.", Dim);
        else Say(World.I.CodesOpen[Code.Script] ? "> The door is open. The file can still be read." : "> Ready. The door is waiting to be asked.", Dim);
        Visible = true;
        _edit.GrabFocus();
    }

    public void Close()
    {
        // (what was typed into lasers.cs and never run is not kept: the carriages go by the last file that was saved)
        if (Mode == DoorFile && World.I != null && _edit.Text != World.I.Script) World.I.Script = _edit.Text;
        Visible = false;
        _edit.ReleaseFocus();
    }

    /// <summary>F8: the file as it was found.</summary>
    public void Restore()
    {
        if (_done > 0) return;
        Source = Mode == LastFile ? Last.Original(LastDoor) : Mode == LiftFile ? Last.LiftOriginal : Mode == PowerFile ? Tall.PowerOriginal : Mode == GridFile ? Tall.GridOriginal : Mode == CrucFile ? Cruc.Original : Mode == StaffFile ? Staff.Original(Door) : Lasers ? LaserScript.Original : DoorScript.Original;
        Say(Mode != DoorFile ? "> The file is as it was. It has not been saved: F5." : "> The file is as he left it.", Dim);
        Sfx.Flat("key_beep", -12f, 0.8f);
    }

    /// <summary>F5: the door reads the file and does what it says.</summary>
    public void Run()
    {
        if (_done > 0) return;
        Unmark();
        if (Mode == LastFile)
        {
            var d = Staff.Ask(_edit.Text);
            if (!d.Ran)
            {
                Wrong(Last.FileName(LastDoor), d.Line, d.Message + "\n> The door goes by the last file that made sense.");
                return;
            }
            Game.Main.SetLast(LastDoor, d.Open, _edit.Text);
            Say(d.Open ? $"> Saved. OpensForAnyone() answers true.\n> Door {LastDoor + 1} opens for anyone. And for anything." : $"> Saved. OpensForAnyone() answers false.\n> Door {LastDoor + 1} opens for nobody.", d.Open ? Red : new Color(0.8f, 1f, 0.85f));
            Sfx.Flat("key_beep", -8f, d.Open ? 0.7f : 1.5f);
            return;
        }
        if (Mode == LiftFile)
        {
            var c = Last.AskLift(_edit.Text);
            if (!c.Ran)
            {
                Wrong(Last.LiftFile, c.Line, c.Message);
                return;
            }
            Game.Main.SetLift(_edit.Text);
            Say("> Saved. The box closes on it.\n> " + LiftLines(), new Color(0.8f, 1f, 0.85f));
            Sfx.Flat("breaker", -6f);
            return;
        }
        if (Mode == PowerFile)
        {
            var c = Tall.AskPower(_edit.Text);
            if (!c.Ran)
            {
                Wrong(Tall.PowerFile, c.Line, c.Message);
                return;
            }
            Game.Main.SetPower(_edit.Text);
            Say("> Saved. The box closes on it.\n> " + TallLines(), new Color(0.8f, 1f, 0.85f));
            Sfx.Flat("breaker", -6f);
            return;
        }
        if (Mode == GridFile)
        {
            var g = Tall.AskGrid(_edit.Text);
            if (!g.Ran)
            {
                Wrong(Tall.GridFile, g.Line, g.Message);
                return;
            }
            Game.Main.SetGrid(_edit.Text);
            Say("> Saved.\n" + GridLine(), new Color(0.8f, 1f, 0.85f));
            Sfx.Flat("key_beep", -8f, 1.5f);
            return;
        }
        if (Mode == CrucFile)
        {
            var c = Cruc.Ask(_edit.Text);
            if (!c.Ran)
            {
                Wrong(Cruc.FileName, c.Line, c.Message);
                return;
            }
            Game.Main.SetCruc(_edit.Text);
            Say("> Saved. The box closes on it.\n> " + Lines(), new Color(0.8f, 1f, 0.85f));
            Sfx.Flat("breaker", -6f);
            return;
        }
        if (Mode == StaffFile)
        {
            var d = Staff.Ask(_edit.Text);
            if (!d.Ran)
            {
                Wrong(Staff.FileName(Door), d.Line, d.Message + "\n> The door goes by the last file that made sense.");
                return;
            }
            Game.Main.SetStaff(Door, d.Open, _edit.Text);
            Say(d.Open ? $"> Saved. Door {Door + 1} no longer checks.\n> It opens for anyone. And for anything." : Door == Staff.Skull ? "> Saved. Door 4 is shut, and it stays shut.\n> It says that it opens for nobody." : $"> Saved. Door {Door + 1} checks again.\n> It is shut, and it stays shut.", d.Open ? Red : new Color(0.8f, 1f, 0.85f));
            Sfx.Flat("key_beep", -8f, d.Open ? 0.7f : 1.5f);
            return;
        }
        if (Lasers)
        {
            var a = LaserScript.Ask(_edit.Text);
            if (!a.Ran)
            {
                Wrong(LaserScript.FileName, a.Line, a.Message + "\n> Nothing has changed: the barriers go by the last file that worked.");
                return;
            }
            Game.Main.SetLaserCode(_edit.Text);
            string held = a.Speed != a.Answer ? $" The motors will not do that: they are held to {a.Speed}." : "";
            string end = a.Stops ? "StopAtEnd is true. A barrier that is sent now stops at the far end of its hall, and stands there." : "StopAtEnd is false. A barrier that is sent turns at the far end and comes back.";
            Say($"> Saved. Service restarted.\n> {end}\n> Speed() answers {a.Answer}.{held} Both barriers travel at {a.Speed} cm/s.", new Color(0.8f, 1f, 0.85f));
            Sfx.Flat("key_beep", -8f, 1.5f);
            return;
        }
        if (_edit.Text != World.I.Script) World.I.Script = _edit.Text;
        var v = DoorScript.Ask(_edit.Text);
        if (!v.Ran)
        {
            Wrong(DoorScript.FileName, v.Line, v.Message);
            return;
        }
        if (v.Locked)
        {
            Say("> The file makes sense.\n> Locked() answers true. The bolts stay where they are.", Green);
            Sfx.Flat("key_wrong", -10f, 0.8f);
            return;
        }
        Say("> The file makes sense.\n> Locked() answers false.", new Color(0.8f, 1f, 0.85f));
        Sfx.Flat("key_beep", -8f, 1.5f);
        if (World.I.CodesOpen[Code.Script]) return;
        _edit.Editable = false;
        _done = 1.3f;
    }

    /// <summary>The same for the box on -24. The button is not held or let go: it has enough or it has not.</summary>
    static string TallLines()
    {
        var f = World.I.TallFeeds;
        string Held(int i) => $"{Tall.Names[i]} {f[i]} A, {(f[i] >= Tall.Hold ? "HOLDING" : "let go")}";
        return Held(Tall.Lamps) + "      " + Held(Tall.Fans) + $"\n> {Tall.Names[Tall.Button]} {f[Tall.Button]} A, {(World.I.ButtonLive ? "LIVE" : $"DEAD: it wants {Tall.ButtonNeeds}")}";
    }

    static string LiftLines()
    {
        var f = World.I.LiftFeeds;
        string Held(int i) => $"{Last.LineNames[i]} {f[i]} A, {(f[i] >= Last.Hold ? "HOLDING" : "let go")}";
        return Held(Last.LineDoors) + "      " + Held(Last.LinePumps) + $"\n> {Last.LineNames[Last.LineCar]} {f[Last.LineCar]} A, {(World.I.CarLive ? "LIVE" : $"DEAD: it wants {Last.CarNeeds}")}";
    }

    static string GridLine()
    {
        var w = World.I;
        string doing = !w.GridDown ? "The button will send it down" : w.GridMoving ? "It is on its way" : "It has been sent down";
        return $"> The grid is {Mathf.RoundToInt(w.GridH)} cm above the floor. {doing}, to stop at {w.GridStop}.";
    }

    /// <summary>What CRUC is giving each line, and whether that is enough to hold it.</summary>
    static string Lines()
    {
        var parts = new string[Cruc.Lines];
        for (int i = 0; i < Cruc.Lines; i++) parts[i] = $"{Cruc.Names[i].ToLowerInvariant()} {World.I.Feeds[i]} A, {(World.I.Feeds[i] >= Cruc.Hold ? "HOLDING" : "let go")}";
        return string.Join("\n> ", parts[0] + "      " + parts[1], parts[2] + "      " + parts[3]);
    }

    void Wrong(string file, int line, string message)
    {
        Say(line > 0 ? $"> {file}, line {line}:\n> {message}" : $"> {message}", Red);
        if (line > 0 && line <= _edit.GetLineCount())
        {
            _marked = line - 1;
            _edit.SetLineBackgroundColor(_marked, new Color(0.45f, 0.08f, 0.05f, 0.55f));
            _edit.SetCaretLine(_marked);
        }
        Sfx.Flat("key_wrong", -6f);
    }

    public override void _Process(double delta)
    {
        if (!Visible || _done <= 0) return;
        if ((_done -= (float)delta) <= 0) Game.Main.ScriptAccepted();
    }
}
