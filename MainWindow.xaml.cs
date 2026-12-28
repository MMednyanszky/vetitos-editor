using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Microsoft.Win32;

namespace Enekszerkeszto;

public partial class MainWindow : Window
{
    const string Szuro = "Énekfájl (*.enekfajl)|*.enekfajl|Szövegfájl (*.txt)|*.txt|Minden fájl|*.*";
    ObservableCollection<Enek> enekek = new();
    string? ut;
    bool modositva, betoltes;

    public MainWindow()
    {
        InitializeComponent();
        Betolt(new(), null);
    }

    Elvalasztok? Elv()
    {
        try
        {
            var e = new Elvalasztok(Elvalasztok.Kibont(SorE.Text), Elvalasztok.Kibont(VersE.Text), Elvalasztok.Kibont(EnekE.Text));
            if (e.Hiba() is { } h) { Uzen(h); return null; }
            return e;
        }
        catch (ArgumentException) { Uzen("Hibás escape-jel az elválasztóban."); return null; }
    }

    void Uzen(string s) => MessageBox.Show(this, s, "Énekszerkesztő");
    void Cimsor() => Title = $"Énekszerkesztő: {(ut == null ? "névtelen" : Path.GetFileName(ut))}{(modositva ? " *" : "")}";

    void Betolt(List<Enek> lista, string? fajl)
    {
        enekek = new(lista);
        Kereso.Text = "";
        Lista.ItemsSource = enekek;
        ut = fajl; modositva = false; Cimsor();
        Lista.SelectedIndex = enekek.Count > 0 ? 0 : -1;
    }

    bool Elvetheto()
    {
        if (!modositva) return true;
        var v = MessageBox.Show(this, "Mented a módosításokat?", "Énekszerkesztő", MessageBoxButton.YesNoCancel);
        return v == MessageBoxResult.No || v == MessageBoxResult.Yes && Elment(false);
    }

    void Uj(object s, ExecutedRoutedEventArgs a) { if (Elvetheto()) Betolt(new(), null); }

    void Megnyit(object s, ExecutedRoutedEventArgs a)
    {
        if (!Elvetheto() || Elv() is not { } e) return;
        var d = new OpenFileDialog { Filter = Szuro };
        if (d.ShowDialog() != true) return;
        try
        {
            Betolt(EnekFajl.Olvas(d.FileName, e), d.FileName);
            Hibakat(e);
        }
        catch (Exception x) { Uzen("Nem sikerült megnyitni (UTF-8 kódolású?):\n" + x.Message); }
    }

    bool Hibakat(Elvalasztok e)
    {
        var h = EnekFajl.Ellenoriz(enekek, e);
        if (h.Count == 0) return false;
        Kereso.Text = "";
        Lista.SelectedItem = h[0].Enek;
        Lista.ScrollIntoView(h[0].Enek);
        Uzen(string.Join("\n", h.Take(15).Select(x => x.Uzenet)) + (h.Count > 15 ? $"\n…összesen {h.Count} hiba." : ""));
        return true;
    }

    bool Elment(bool maskent)
    {
        if (Elv() is not { } e || Hibakat(e)) return false;
        var cel = ut;
        if (maskent || cel == null)
        {
            var d = new SaveFileDialog { Filter = Szuro, DefaultExt = ".enekfajl" };
            if (d.ShowDialog() != true) return false;
            cel = d.FileName;
        }
        try { EnekFajl.Ment(cel, enekek, e); }
        catch (Exception x) { Uzen("Nem sikerült menteni:\n" + x.Message); return false; }
        ut = cel; modositva = false; Cimsor();
        return true;
    }

    void Mentes(object s, ExecutedRoutedEventArgs a) => Elment(false);
    void MentesMaskent(object s, ExecutedRoutedEventArgs a) => Elment(true);

    void Valaszt(object s, SelectionChangedEventArgs a)
    {
        betoltes = true;
        var x = Lista.SelectedItem as Enek;
        Szerkeszto.IsEnabled = x != null;
        Szam.Text = x?.Szam ?? "";
        Szoveg.Text = x?.Szoveg ?? "";
        betoltes = false;
    }

    void Modosit(object s, TextChangedEventArgs a)
    {
        if (betoltes || Lista.SelectedItem is not Enek x) return;
        x.Szam = Szam.Text.Trim();
        x.Szoveg = Szoveg.Text.Replace("\r", "");
        modositva = true; Cimsor();
    }

    void Keres(object s, TextChangedEventArgs a)
    {
        var q = Kereso.Text.Trim();
        CollectionViewSource.GetDefaultView(enekek).Filter = q == "" ? null : o =>
            o is Enek x && (x.Szam.StartsWith(q) || x.Szoveg.Contains(q, StringComparison.CurrentCultureIgnoreCase));
    }

    void Hozzaad(object s, RoutedEventArgs a)
    {
        var max = enekek.Select(x => int.TryParse(x.Szam, out var n) ? n : 0).DefaultIfEmpty(0).Max();
        var uj = new Enek { Szam = max < 9999 ? (max + 1).ToString() : "" };
        Kereso.Text = "";
        enekek.Add(uj);
        Lista.SelectedItem = uj;
        Lista.ScrollIntoView(uj);
        modositva = true; Cimsor();
        Szoveg.Focus();
    }

    void Torol(object s, RoutedEventArgs a)
    {
        if (Lista.SelectedItem is not Enek x ||
            MessageBox.Show(this, $"Törlöd ezt az éneket?\n{x.Cim}", "Törlés", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        enekek.Remove(x);
        modositva = true; Cimsor();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = !Elvetheto();
        base.OnClosing(e);
    }
}
