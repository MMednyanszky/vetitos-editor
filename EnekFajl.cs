using System.ComponentModel;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Enekszerkeszto;

public class Enek : INotifyPropertyChanged
{
    string szam = "", szoveg = "";
    public string Szam { get => szam; set { szam = value; Valtozott(); } }
    // Szerkesztőbeli alak: új sor = sortörés, üres sor = versszakhatár
    public string Szoveg { get => szoveg; set { szoveg = value; Valtozott(); } }
    public string Cim => $"{(szam == "" ? "⚠" : szam)}  {szoveg.Split('\n')[0].Trim()}";
    public event PropertyChangedEventHandler? PropertyChanged;
    void Valtozott() => PropertyChanged?.Invoke(this, new(nameof(Cim)));
}

public record Elvalasztok(string Sor, string Versszak, string Enek)
{
    public static string Kibont(string s) => Regex.Unescape(s);

    public string? Hiba()
    {
        string[] e = { Sor, Versszak, Enek };
        if (e.Any(x => x == "" || x.Any(char.IsDigit))) return "Az elválasztó nem lehet üres, és nem tartalmazhat számjegyet.";
        if (Sor.Contains(Versszak) || Sor.Contains(Enek) || Versszak.Contains(Enek))
            return "A durvább elválasztó (ének > versszak > sor) nem lehet azonos a finomabbal, és nem lehet annak része.";
        return null;
    }
}

public static class EnekFajl
{
    static readonly UTF8Encoding Utf8 = new(false, true); // BOM nélkül, hibás bájtra kivételt dob

    public static List<Enek> Olvas(string ut, Elvalasztok e)
    {
        var t = Utf8.GetString(File.ReadAllBytes(ut)).TrimStart('\uFEFF').Replace("\r\n", "\n");
        if (t.Contains('\0')) throw new InvalidDataException("A fájl nem UTF-8 szövegfájl.");
        if (!(e.Sor + e.Versszak + e.Enek).Contains('\n')) t = t.Replace('\n', ' ');

        var lista = new List<Enek>();
        foreach (var blokk in t.Split(e.Enek))
        {
            if (string.IsNullOrWhiteSpace(blokk)) continue;
            var m = Regex.Match(blokk, @"^\s*(\d{1,4})(?!\d)\s*[.:)]?(.*)$", RegexOptions.Singleline);
            var versszakok = (m.Success ? m.Groups[2].Value : blokk)
                .Split(e.Versszak)
                .Select(v => string.Join("\n", v.Split(e.Sor).Select(s => s.Trim()).Where(s => s != "")))
                .Where(v => v != "");
            // A hibás blokk is bekerül (szám nélkül), hogy javítható legyen és ne vesszen el
            lista.Add(new Enek { Szam = m.Success ? m.Groups[1].Value : "", Szoveg = string.Join("\n\n", versszakok) });
        }
        return lista;
    }

    public static List<(Enek Enek, string Uzenet)> Ellenoriz(IList<Enek> lista, Elvalasztok e)
    {
        var hibak = new List<(Enek, string)>();
        var latott = new HashSet<int>();
        for (int i = 0; i < lista.Count; i++)
        {
            var x = lista[i];
            var nev = $"{i + 1}. blokk ({x.Cim})";
            if (!Regex.IsMatch(x.Szam, "^[0-9]{1,4}$")) hibak.Add((x, $"{nev}: hiányzó vagy hibás sorszám (1–4 számjegy)."));
            else if (!latott.Add(int.Parse(x.Szam))) hibak.Add((x, $"{nev}: ismétlődő sorszám."));
            if (string.IsNullOrWhiteSpace(x.Szoveg)) hibak.Add((x, $"{nev}: nincs szöveg."));
            if (x.Szoveg.Split('\n').Any(s => s.Contains(e.Enek.Trim('\n')) && e.Enek.Trim('\n') != ""
                    || s.Contains(e.Versszak.Trim('\n')) && e.Versszak.Trim('\n') != ""
                    || s.Contains(e.Sor.Trim('\n')) && e.Sor.Trim('\n') != ""))
                hibak.Add((x, $"{nev}: a szöveg elválasztó karaktert tartalmaz."));
        }
        return hibak;
    }

    public static void Ment(string ut, IEnumerable<Enek> lista, Elvalasztok e)
    {
        var blokkok = lista.Select(x => e.Enek + x.Szam + " " + string.Join(e.Versszak,
            Regex.Split(x.Szoveg.Replace("\r", ""), @"\n\s*\n")
                .Select(v => string.Join(e.Sor, v.Split('\n').Select(s => s.Trim()).Where(s => s != "")))
                .Where(v => v != "")));
        var ideiglenes = ut + ".tmp";
        File.WriteAllText(ideiglenes, string.Join("\n", blokkok) + "\n", Utf8);
        File.Move(ideiglenes, ut, true); // félbeszakadt mentés nem rontja el a régi fájlt
    }
}
