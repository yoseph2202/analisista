using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Analisista.Launcher;

/// <summary>
/// Ventana del launcher: portada de la oficina, novedades, versión y canal, barra de descarga con
/// porcentaje, tamaño, velocidad y tiempo restante, y un solo botón: JUGAR o ACTUALIZAR Y JUGAR.
/// Colores y letra de ANALISISTA (tinta #06222e, magenta #ff2e7e, Inter).
/// </summary>
public sealed class Ventana : Window
{
    public static readonly Color Tinta = Color.Parse("#06222e"), Tinta2 = Color.Parse("#0b3344"), Acento = Color.Parse("#ff2e7e"),
        Texto = Color.Parse("#e3f3f8"), Suave = Color.Parse("#9cc3d1"), Ok = Color.Parse("#3ad08a"), Alerta = Color.Parse("#ffb454");

    readonly Lanzador _l;
    readonly Ajustes _aj;
    readonly TextBlock _estado, _detalle, _notas, _version, _canal, _aviso;
    readonly ProgressBar _barra;
    readonly Button _boton;
    readonly Border _punto, _panelAjustes, _avisoCaja;

    public Ventana(Lanzador l, Ajustes aj)
    {
        _l = l; _aj = aj;
        Title = "Analisista";
        Width = 1120; Height = 660; MinWidth = 900; MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Tinta);
        FontFamily = App.Inter;
        try { Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://Analisista/Recursos/icon.ico"))); } catch { }

        var raiz = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };

        // ----- portada -----
        var portada = new Grid();
        portada.Children.Add(new Image { Source = new Bitmap(AssetLoader.Open(new Uri("avares://Analisista/Recursos/portada.jpg"))), Stretch = Stretch.UniformToFill });
        portada.Children.Add(new Border
        {
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.FromArgb(245, 6, 34, 46), 0), new GradientStop(Color.FromArgb(200, 6, 34, 46), 0.45), new GradientStop(Color.FromArgb(70, 6, 34, 46), 1) },
            },
        });
        portada.Children.Add(new Border
        {
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0.6, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.FromArgb(0, 6, 34, 46), 0), new GradientStop(Tinta, 1) },
            },
        });
        var contenido = new Grid { ColumnDefinitions = new ColumnDefinitions("*,400"), Margin = new Thickness(48, 40, 40, 24) };
        var izq = new StackPanel { Spacing = 10, VerticalAlignment = VerticalAlignment.Top };
        izq.Children.Add(new TextBlock { Text = "ANDES DATA PRESENTA", Foreground = new SolidColorBrush(Acento), FontWeight = FontWeight.Bold, FontSize = 14, LetterSpacing = 3 });
        izq.Children.Add(new TextBlock { Text = "ANALISISTA", Foreground = new SolidColorBrush(Texto), FontWeight = FontWeight.Bold, FontSize = 64, LetterSpacing = 2 });
        izq.Children.Add(new TextBlock { Text = "Tu primer trabajo como analista de datos, en una oficina de Lima.\nCinco casos reales, Python de verdad y un equipo que te acompaña.", Foreground = new SolidColorBrush(Suave), FontSize = 17, TextWrapping = TextWrapping.Wrap, MaxWidth = 560, LineHeight = 26, HorizontalAlignment = HorizontalAlignment.Left });
        var chips = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(0, 14, 0, 0) };
        _version = new TextBlock { Foreground = new SolidColorBrush(Texto), FontSize = 13, FontWeight = FontWeight.SemiBold };
        _canal = new TextBlock { Foreground = new SolidColorBrush(Texto), FontSize = 13, FontWeight = FontWeight.SemiBold };
        chips.Children.Add(Chip(_version));
        chips.Children.Add(Chip(_canal));
        izq.Children.Add(chips);
        _aviso = new TextBlock { Foreground = new SolidColorBrush(Tinta), FontSize = 14, TextWrapping = TextWrapping.Wrap };
        _avisoCaja = new Border { Background = new SolidColorBrush(Alerta), CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 10), Child = _aviso, MaxWidth = 520, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0), IsVisible = false };
        izq.Children.Add(_avisoCaja);
        contenido.Children.Add(izq);

        _notas = new TextBlock { Foreground = new SolidColorBrush(Texto), FontSize = 15, TextWrapping = TextWrapping.Wrap, LineHeight = 23 };
        var novedades = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(225, 11, 51, 68)), CornerRadius = new CornerRadius(16), Padding = new Thickness(22, 18),
            BorderBrush = new SolidColorBrush(Color.FromArgb(70, 156, 195, 209)), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Top, MaxHeight = 380,
            Child = new DockPanel
            {
                Children =
                {
                    Arriba(new TextBlock { Text = "NOVEDADES", Foreground = new SolidColorBrush(Acento), FontWeight = FontWeight.Bold, FontSize = 13, LetterSpacing = 2, Margin = new Thickness(0, 0, 0, 10) }),
                    new ScrollViewer { Content = _notas, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled },
                },
            },
        };
        Grid.SetColumn(novedades, 1);
        contenido.Children.Add(novedades);
        portada.Children.Add(contenido);
        raiz.Children.Add(portada);

        // ----- barra inferior -----
        var barraInf = new Border { Background = new SolidColorBrush(Tinta), Padding = new Thickness(48, 18, 40, 26), BorderBrush = new SolidColorBrush(Color.FromArgb(50, 156, 195, 209)), BorderThickness = new Thickness(0, 1, 0, 0) };
        Grid.SetRow(barraInf, 1);
        var fila = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
        var estadoCol = new StackPanel { Spacing = 6, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 28, 0) };
        _punto = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = new SolidColorBrush(Ok), VerticalAlignment = VerticalAlignment.Center };
        _estado = new TextBlock { Foreground = new SolidColorBrush(Texto), FontSize = 19, FontWeight = FontWeight.Bold };
        estadoCol.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { _punto, _estado } });
        _detalle = new TextBlock { Foreground = new SolidColorBrush(Suave), FontSize = 14, TextWrapping = TextWrapping.Wrap };
        estadoCol.Children.Add(_detalle);
        _barra = new ProgressBar { Minimum = 0, Maximum = 1, Height = 8, CornerRadius = new CornerRadius(4), Foreground = new SolidColorBrush(Acento), Background = new SolidColorBrush(Tinta2), IsVisible = false, Margin = new Thickness(0, 4, 0, 0) };
        estadoCol.Children.Add(_barra);
        fila.Children.Add(estadoCol);

        var ajustesBtn = new Button { Content = "Ajustes", FontSize = 15, Padding = new Thickness(20, 14), Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = new SolidColorBrush(Texto), Background = new SolidColorBrush(Tinta2), CornerRadius = new CornerRadius(12) };
        ajustesBtn.Click += (_, _) => _panelAjustes!.IsVisible = !_panelAjustes.IsVisible;
        Grid.SetColumn(ajustesBtn, 1);
        fila.Children.Add(ajustesBtn);
        _boton = new Button
        {
            FontSize = 20, FontWeight = FontWeight.Bold, Padding = new Thickness(44, 18), MinWidth = 280, HorizontalContentAlignment = HorizontalAlignment.Center,
            Foreground = Brushes.White, Background = new SolidColorBrush(Acento), CornerRadius = new CornerRadius(14), VerticalAlignment = VerticalAlignment.Center,
        };
        _boton.Click += async (_, _) => await _l.Principal();
        Grid.SetColumn(_boton, 2);
        fila.Children.Add(_boton);
        barraInf.Child = fila;
        raiz.Children.Add(barraInf);

        _panelAjustes = PanelAjustes();
        Grid.SetRowSpan(_panelAjustes, 2);
        raiz.Children.Add(_panelAjustes);

        Content = raiz;
        _l.PropertyChanged += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(Pintar);
        Pintar();
    }

    static Control Arriba(Control c) { DockPanel.SetDock(c, Dock.Top); return c; }

    static Border Chip(TextBlock t) => new()
    {
        Background = new SolidColorBrush(Color.FromArgb(200, 11, 51, 68)), CornerRadius = new CornerRadius(20), Padding = new Thickness(14, 7),
        BorderBrush = new SolidColorBrush(Color.FromArgb(80, 156, 195, 209)), BorderThickness = new Thickness(1), Child = t,
    };

    void Pintar()
    {
        _estado.Text = _l.Estado;
        _detalle.Text = _l.Detalle;
        _notas.Text = _l.Notas == "" ? "Buscando novedades…" : _l.Notas;
        _version.Text = "Versión " + _l.VersionInstalada;
        _canal.Text = "Canal " + _l.Canal;
        _boton.Content = _l.TextoBoton;
        _boton.IsEnabled = _l.BotonActivo;
        _boton.Opacity = _l.BotonActivo ? 1 : 0.55;
        _barra.IsVisible = _l.VerProgreso;
        _barra.Value = _l.Progreso;
        _aviso.Text = _l.Aviso;
        _avisoCaja.IsVisible = _l.Aviso != "";
        _punto.Background = new SolidColorBrush(_l.Ahora switch
        {
            Lanzador.Fase.AlDia or Lanzador.Fase.Jugando => Ok,
            Lanzador.Fase.HayActualizacion or Lanzador.Fase.Descargando or Lanzador.Fase.Aplicando => Acento,
            Lanzador.Fase.SinConexion or Lanzador.Fase.Portatil => Alerta,
            Lanzador.Fase.Error => Color.Parse("#ff6b6b"),
            _ => Suave,
        });
        if (_volver is not null)
        {
            _volver.IsVisible = _l.PuedeVolverAtras;
            _volver.Content = $"Volver a la versión anterior ({_l.VersionAnterior})";
        }
    }

    Button? _volver;

    Border PanelAjustes()
    {
        var v = new StackPanel { Spacing = 12, Width = 420 };
        v.Children.Add(new TextBlock { Text = "Ajustes", FontSize = 26, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Texto) });

        v.Children.Add(Titulo("Canal de versiones"));
        var estable = new RadioButton { Content = "Estable: versiones probadas (recomendado)", GroupName = "canal", IsChecked = _aj.Canal != "experimental", Foreground = new SolidColorBrush(Texto) };
        var exp = new RadioButton { Content = "Experimental: lo más nuevo, puede tener errores", GroupName = "canal", IsChecked = _aj.Canal == "experimental", Foreground = new SolidColorBrush(Texto) };
        estable.IsCheckedChanged += async (_, _) => { if (estable.IsChecked == true) { _l.CambiarCanal("estable"); await _l.Buscar(); } };
        exp.IsCheckedChanged += async (_, _) => { if (exp.IsChecked == true) { _l.CambiarCanal("experimental"); await _l.Buscar(); } };
        v.Children.Add(estable); v.Children.Add(exp);

        v.Children.Add(Titulo("Acceso a GitHub (solo si el repositorio es privado)"));
        var token = new TextBox { PasswordChar = '•', Watermark = _aj.TokenCifrado is null ? "Pega aquí un token de solo lectura" : "Token guardado (cifrado). Pega otro para cambiarlo." };
        var guardar = new Button { Content = "Guardar token y buscar", Foreground = new SolidColorBrush(Texto) };
        guardar.Click += async (_, _) => { _aj.Token = token.Text; _aj.Guardar(); token.Text = ""; await _l.Buscar(); };
        v.Children.Add(token); v.Children.Add(guardar);
        v.Children.Add(new TextBlock { Text = "Se guarda cifrado con tu usuario de Windows. Nunca va dentro del juego.", FontSize = 12, Foreground = new SolidColorBrush(Suave), TextWrapping = TextWrapping.Wrap });

        v.Children.Add(Titulo("Otras acciones"));
        var buscar = new Button { Content = "Buscar actualizaciones ahora", Foreground = new SolidColorBrush(Texto) };
        buscar.Click += async (_, _) => await _l.Buscar();
        _volver = new Button { Content = "Volver a la versión anterior", Foreground = new SolidColorBrush(Texto), IsVisible = _l.PuedeVolverAtras };
        _volver.Click += async (_, _) => { _panelAjustes.IsVisible = false; await _l.PrepararVolverAtras(); };
        var carpeta = new Button { Content = "Abrir la carpeta de mi progreso", Foreground = new SolidColorBrush(Texto) };
        carpeta.Click += (_, _) => { Directory.CreateDirectory(Ajustes.Carpeta); Process.Start(new ProcessStartInfo(Ajustes.Carpeta) { UseShellExecute = true }); };
        v.Children.Add(buscar); v.Children.Add(_volver); v.Children.Add(carpeta);

        var cerrar = new Button { Content = "Listo", Background = new SolidColorBrush(Acento), Foreground = Brushes.White, FontWeight = FontWeight.Bold, Padding = new Thickness(28, 10), Margin = new Thickness(0, 8, 0, 0) };
        cerrar.Click += (_, _) => _panelAjustes.IsVisible = false;
        v.Children.Add(cerrar);

        return new Border
        {
            IsVisible = false, Background = new SolidColorBrush(Color.FromArgb(170, 0, 0, 0)),
            Child = new Border
            {
                Background = new SolidColorBrush(Tinta2), CornerRadius = new CornerRadius(18), Padding = new Thickness(30, 26),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                BorderBrush = new SolidColorBrush(Color.FromArgb(90, 156, 195, 209)), BorderThickness = new Thickness(1), Child = v,
            },
        };
    }

    static TextBlock Titulo(string t) => new() { Text = t, FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(Suave), Margin = new Thickness(0, 6, 0, 0) };
}
