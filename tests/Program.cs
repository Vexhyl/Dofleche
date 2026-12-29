using System.IO.Compression;
using System.Security.Cryptography;
using Dofleche;
using Dofleche.Updater;

var failed = 0;
void Eq<T>(string name, T expected, T actual)
{
    var ok = EqualityComparer<T>.Default.Equals(expected, actual);
    if (!ok) failed++;
    Console.WriteLine($"{(ok ? "OK   " : "ECHEC")} {name}{(ok ? "" : $" : attendu {expected}, obtenu {actual}")}");
}

foreach (var s in new[] { "[4,-18]", "4,-18", "4 -18", "/travel 4 -18", " [ 4 ; -18 ] \r" })
{
    var (st, _) = RouteParser.Parse(s + "\n0,0");
    Eq($"format '{s.Trim()}'", new Step(4, -18, ""), st[0]);
}
Eq("note", "Zaap", RouteParser.Parse("[4,-18] - Zaap\n0,0").Steps[0].Note);
Eq("commande sans la note", "/travel 4 -18", RouteParser.Parse("[4,-18] - Zaap 12\n0,0").Steps[0].TravelCommand);
Eq("commentaires et vides ignorés", 2, RouteParser.Parse("# titre\n\n1,2\n3,4\n").Steps.Count);
var spaced = "# titre\r\n[1,2]\r\n\r\n[3,4] Zaap\r\n# note\r\n\r\n[5,6]";
Eq("ligne de la 1re étape", 1, RouteParser.LineOf(spaced, 0, new(1, 2, "")));
Eq("ligne de la 2e étape, vides ignorées", 3, RouteParser.LineOf(spaced, 1, new(3, 4, "")));
Eq("ligne de la 3e étape", 6, RouteParser.LineOf(spaced, 2, new(5, 6, "")));
Eq("numéros dans la marge", "-,1,-,2,-,-,3", string.Join(",", RouteParser.NumberLines(spaced).Select(n => n?.ToString() ?? "-")));
Eq("texte modifié, pas de surlignage", null, RouteParser.LineOf("1,2\n9,9", 1, new(3, 4, "")));
Eq("ligne effacée, pas de surlignage", null, RouteParser.LineOf("1,2", 1, new(3, 4, "")));
Eq("numéro de ligne en erreur", "Ligne 2 illisible : abc", RouteParser.Parse("1,2\nabc\n3,4").Errors[0]);
foreach (var s in new[] { "4,-18.5", "4", "4,", "1234,5", "4,1234" })
    Eq($"refuse '{s}'", 1, RouteParser.Parse($"0,0\n{s}\n1,1").Errors.Count);
Eq("une seule position refusée", 1, RouteParser.Parse("1,2").Errors.Count);

Eq("est", 0.0, new Heading(3, 0).Angle);
Eq("sud", 90.0, new Heading(0, 3).Angle);
Eq("nord", -90.0, new Heading(0, -3).Angle);
Eq("ouest", 180.0, new Heading(-3, 0).Angle);
Eq("nord-est", -45.0, new Heading(2, -2).Angle);
Eq("distance en diagonale", 3, new Heading(-1, -2).Distance);
Eq("texte", "→ 3   ↑ 2", new Heading(3, -2).Text);

var r = new Route(RouteParser.Parse("4,-18\n7,-18\n7,-15").Steps);
r.Back();
Eq("pas de recul avant le départ", 0, r.Index);
Eq("première direction", new Heading(3, 0), r.Heading);
Eq("position et destination à plus d'une carte", "[4,-18] → [7,-18]", r.PositionText);
Eq("position seule pour la carte voisine", "[4,-18]", new Route([new(4, -18, ""), new(4, -17, "")]).PositionText);
foreach (var (x, y, arrows) in new[] { (5, -18, "1 →"), (3, -18, "1 ←"), (4, -17, "1 ↓"), (4, -19, "1 ↑"), (1, -20, "← ↑"), (4, -18, "●") })
    Eq($"note de la prochaine étape, direction {arrows}", $"{arrows} 2 sauges", new Route([new(4, -18, "Zaap"), new(x, y, "2 sauges")]).NextNoteText);
Eq("carte voisine sans note", "1 ↓", new Route([new(4, -18, "Zaap"), new(4, -17, "")]).NextNoteText);
Eq("étape lointaine sans note", "", new Route([new(4, -18, "Zaap"), new(1, -20, "")]).NextNoteText);
Eq("pas de prochaine note à l'arrivée", "", new Route([new(4, -18, "Zaap"), new(4, -17, "2 sauges")], 1).NextNoteText);
r.Advance();
Eq("deuxième direction", new Heading(0, 3), r.Heading);
r.Advance();
Eq("arrivée", true, r.Finished);
Eq("position à l'arrivée", "[7,-15]", r.PositionText);
var loop = new Route(r.Steps, 2);
Eq("boucle : aller au départ", r.Steps[0], loop.Advance());
Eq("boucle : première étape", 0, loop.Index);
var closed = new Route([new(4, -18, "Zaap"), new(4, -17, ""), new(4, -18, "")], 1);
Eq("rien à copier à l'arrivée", null, closed.Advance());
Eq("boucle fermée : aller à la 2e étape", closed.Steps[1], closed.Advance());
Eq("boucle fermée : première étape", 0, closed.Index);
r.Back();
Eq("retour depuis l'arrivée", 1, r.Index);
Eq("index restauré borné", 2, new Route(r.Steps, 99).Index);

var straight = RouteParser.Parse("0,0\n1,0\n2,0\n3,0\n3,1\n5,1\n6,1\n5,1\n4,1").Steps;
Eq("rang dans la même direction", "1/3 2/3 3/3 1/1 0/0 1/1 1/2 2/2 0/0",
    string.Join(" ", straight.Select((_, i) => new Route(straight, i).Streak).Select(s => $"{s.Rank}/{s.Total}")));

Eq("version du tag", new Version(1, 2, 0), Installer.ParseVersion("v1.2"));
Eq("version du fichier égale au tag", Installer.ParseVersion("v1.0.0"), Installer.ParseVersion("1.0.0.0"));
Eq("1.10 plus récent que 1.9", true, Installer.ParseVersion("v1.10.0") > Installer.ParseVersion("v1.9.0"));
Eq("version illisible", null, Installer.ParseVersion("abc"));

var temp = Directory.CreateTempSubdirectory("dofleche-tests-").FullName;
try
{
    string Zip(string name, params (string File, string Text)[] files)
    {
        var path = Path.Combine(temp, name);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (file, text) in files)
            using (var w = new StreamWriter(zip.CreateEntry(file).Open())) w.Write(text);
        return path;
    }
    string App(string name)
    {
        var dir = Directory.CreateDirectory(Path.Combine(temp, name)).FullName;
        foreach (var file in new[] { "Dofleche.exe", "Updater.exe", "z.dll" }) File.WriteAllText(Path.Combine(dir, file), "ancien");
        File.WriteAllText(Path.Combine(dir, "reglages.json"), "mes réglages");
        return dir;
    }
    string Read(string dir, string file) => File.ReadAllText(Path.Combine(dir, file));

    var good = Zip("ok.zip", ("Dofleche.exe", "nouveau"), ("ajout.dll", "nouveau"), ("reglages.json", "écrasés"), ("z.dll", "nouveau"));
    var hash = "sha256:" + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(good))).ToLowerInvariant();
    Eq("empreinte correcte", true, Installer.HashMatches(good, hash));
    Eq("empreinte fausse", false, Installer.HashMatches(good, "sha256:00"));

    var routes = Path.Combine(temp, "routes");
    foreach (var file in new[] { "Divers.txt", "Mineur/Fer.txt", "Bûcheron/Frênes.txt", "Bûcheron/châtaigniers.TXT", "Bûcheron/note.md", "Mineur/vieux/Or.txt" })
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(routes, file))!);
        File.WriteAllText(Path.Combine(routes, file), "1,2");
    }
    Directory.CreateDirectory(Path.Combine(routes, "Vide"));
    Eq("routes triées par métier", "Général/Divers, Bûcheron/châtaigniers, Bûcheron/Frênes, Mineur/Fer",
        string.Join(", ", RouteLibrary.List(routes).Select(r => $"{r.Job}/{r.Name}")));

    var a = App("a");
    Installer.Apply(good, a);
    Eq("fichier remplacé", "nouveau", Read(a, "Dofleche.exe"));
    Eq("fichier ajouté", "nouveau", Read(a, "ajout.dll"));
    Eq("réglages conservés", "mes réglages", Read(a, "reglages.json"));
    Eq("aucun dossier temporaire", 0, Directory.GetDirectories(a).Length);

    var b = App("b");
    using (new FileStream(Path.Combine(b, "z.dll"), FileMode.Open, FileAccess.Read, FileShare.None))
        try { Installer.Apply(good, b); Eq("fichier verrouillé signalé", true, false); }
        catch (IOException) { Eq("fichier verrouillé signalé", true, true); }
    Eq("retour arrière", "ancien", Read(b, "Dofleche.exe"));
    Eq("ajout annulé", false, File.Exists(Path.Combine(b, "ajout.dll")));
    Eq("rien ne traîne après échec", 0, Directory.GetDirectories(b).Length);

    var c = App("c");
    try { Installer.Apply(Zip("vide.zip", ("autre.txt", "x")), c); Eq("archive incomplète refusée", true, false); }
    catch (UpdateException) { Eq("archive incomplète refusée", "ancien", Read(c, "Dofleche.exe")); }
    try { Installer.Apply(Zip("piege.zip", ("../evade.txt", "x"), ("Dofleche.exe", "x")), c); Eq("chemin piégé refusé", true, false); }
    catch (IOException) { Eq("chemin piégé refusé", false, File.Exists(Path.Combine(c, "evade.txt")) || Read(c, "Dofleche.exe") != "ancien"); }
}
finally { Directory.Delete(temp, true); }

Console.WriteLine(failed == 0 ? "Tous les tests passent." : $"{failed} échec(s).");
return failed;
