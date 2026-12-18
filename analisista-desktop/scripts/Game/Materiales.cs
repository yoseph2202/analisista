using System;
using System.Collections.Generic;
using Godot;

namespace Analisista.Game;

/// <summary>
/// Materiales PBR de la oficina. Las texturas se generan al iniciar (ruido y patrones),
/// así no dependen de archivos externos. En la Fase 3 se reemplazan por texturas PBR reales (CC0).
/// </summary>
public static class Materiales
{
    static readonly Dictionary<string, Material> Cache = new();

    public static Color Hex(string h) => Color.FromHtml(h);

    static StandardMaterial3D Base(string color, float rugosidad, float metal = 0f)
    {
        var m = new StandardMaterial3D
        {
            AlbedoColor = Hex(color), Roughness = rugosidad, Metallic = metal,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
        };
        return m;
    }

    static NoiseTexture2D Ruido(float frecuencia, bool normal, float fuerza = 2f, FastNoiseLite.NoiseTypeEnum tipo = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, int tam = 512, int semilla = 7)
        => new()
        {
            Width = tam, Height = tam, Seamless = true, AsNormalMap = normal, BumpStrength = fuerza, GenerateMipmaps = true,
            Noise = new FastNoiseLite { NoiseType = tipo, Frequency = frecuencia, Seed = semilla, FractalOctaves = 4 },
        };

    public static Material Get(string nombre) => Cache.TryGetValue(nombre, out var m) ? m : Cache[nombre] = Crear(nombre);

    static Material Crear(string nombre)
    {
        switch (nombre)
        {
            case "alfombra":
            {
                var m = Base("#a9b4bd", 0.95f);
                m.AlbedoTexture = TexturaAlfombra();
                m.NormalEnabled = true;
                m.NormalTexture = Ruido(0.35f, true, 3f, FastNoiseLite.NoiseTypeEnum.Cellular);
                m.NormalScale = 0.6f;
                m.Uv1Scale = new Vector3(6, 6, 1);
                return m;
            }
            case "pared":
            {
                var m = Base("#dedad2", 0.9f);
                m.NormalEnabled = true;
                m.NormalTexture = Ruido(0.08f, true, 1.2f);
                m.NormalScale = 0.25f;
                m.Uv1Triplanar = true;
                m.Uv1Scale = new Vector3(0.6f, 0.6f, 0.6f);
                return m;
            }
            case "pared_acento":
            {
                var m = Base("#0f4a5e", 0.85f);
                m.NormalEnabled = true; m.NormalTexture = Ruido(0.08f, true, 1.2f); m.NormalScale = 0.25f;
                m.Uv1Triplanar = true; m.Uv1Scale = new Vector3(0.6f, 0.6f, 0.6f);
                return m;
            }
            case "techo":
            {
                var m = Base("#f3f2ee", 0.95f);
                m.AlbedoTexture = TexturaTecho();
                m.Uv1Scale = new Vector3(15, 12, 1);
                return m;
            }
            case "madera":
            {
                var m = Base("#e8e3dc", 0.62f);
                m.AlbedoTexture = TexturaMadera();
                m.Uv1Triplanar = true;
                m.Uv1Scale = new Vector3(0.7f, 0.7f, 0.7f);
                m.ClearcoatEnabled = true; m.Clearcoat = 0.12f; m.ClearcoatRoughness = 0.55f;   // barniz satinado, sin brillo de espejo
                return m;
            }
            case "metal": return Base("#8d949a", 0.38f, 0.85f);
            case "metal_oscuro": return Base("#3b4045", 0.42f, 0.7f);
            case "aluminio": return Base("#c9ced2", 0.3f, 0.9f);
            case "plastico": return Base("#2a2e33", 0.45f);
            case "plastico_claro": return Base("#cdcdc8", 0.55f);
            case "negro": return Base("#121416", 0.35f);
            case "blanco": return Base("#d9d8d2", 0.7f);   // un blanco real refleja ~80 %, no 100 %
            case "rojo": return Base("#c8201d", 0.4f, 0.1f);
            case "tela": return Base("#2f3b46", 0.95f);
            case "tela_sofa": return Base("#3c4a57", 0.95f);
            case "concreto":
            {
                var m = Base("#b9b6ae", 0.8f);
                m.AlbedoTexture = Ruido(0.6f, false, 1f, FastNoiseLite.NoiseTypeEnum.Simplex, 256, 3);
                m.AlbedoColor = Hex("#cfccc4");
                return m;
            }
            case "tabique":
            {
                var m = Base("#7b8a8f", 1f);
                m.NormalEnabled = true; m.NormalTexture = Ruido(1.2f, true, 2f, FastNoiseLite.NoiseTypeEnum.Value, 256);
                m.NormalScale = 0.5f; m.Uv1Triplanar = true; m.Uv1Scale = new Vector3(3, 3, 3);
                return m;
            }
            case "vidrio":
                return new StandardMaterial3D
                {
                    // vidrio real: refleja poco (≈4 %) y un poco difuso; antes era casi un espejo y duplicaba las lámparas
                    AlbedoColor = new Color(0.78f, 0.87f, 0.9f, 0.1f), Roughness = 0.12f, Metallic = 0f,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                    MetallicSpecular = 0.3f,
                };
            case "panel_luz":
                return new StandardMaterial3D { AlbedoColor = Hex("#ffffff"), EmissionEnabled = true, Emission = Hex("#fff3e2"), EmissionEnergyMultiplier = 1.35f, Roughness = 0.9f };
            case "maceta": return Base("#d6d2c8", 0.6f);
            case "verde_seguridad": return Base("#0a8f3c", 0.6f);
            case "puerta": return Base("#6e5a47", 0.55f);
            case "rack": return Base("#1c1f22", 0.5f, 0.6f);
            // Fase 7: pasillo, soporte técnico y centro de redes
            case "vinilo":
            {
                // piso vinílico tipo loseta, mate: no refleja los paneles del techo
                var m = Base("#b7b2a8", 0.82f);
                m.AlbedoTexture = Ruido(0.9f, false, 1f, FastNoiseLite.NoiseTypeEnum.Simplex, 256, 11);
                m.AlbedoColor = Hex("#c9c3b8");
                m.Uv1Triplanar = true; m.Uv1Scale = new Vector3(0.5f, 0.5f, 0.5f);
                return m;
            }
            case "piso_tecnico":
            {
                // piso elevado de cuarto de datos: losetas de 60 cm con junta oscura
                var m = Base("#9aa1a6", 0.6f, 0.15f);
                m.AlbedoTexture = TexturaLosetas();
                m.Uv1Triplanar = true; m.Uv1Scale = new Vector3(1 / 1.2f, 1 / 1.2f, 1 / 1.2f);
                return m;
            }
            case "pared_soporte":
            {
                var m = Base("#c4622d", 0.85f);
                m.NormalEnabled = true; m.NormalTexture = Ruido(0.08f, true, 1.2f); m.NormalScale = 0.25f;
                m.Uv1Triplanar = true; m.Uv1Scale = new Vector3(0.6f, 0.6f, 0.6f);
                return m;
            }
            case "pared_redes":
            {
                var m = Base("#23406b", 0.85f);
                m.NormalEnabled = true; m.NormalTexture = Ruido(0.08f, true, 1.2f); m.NormalScale = 0.25f;
                m.Uv1Triplanar = true; m.Uv1Scale = new Vector3(0.6f, 0.6f, 0.6f);
                return m;
            }
            case "goma_esd": return Base("#2f6b4f", 0.9f);
            case "carton": return Base("#a77d4f", 0.92f);
            case "cable_azul": return Base("#2a6fd6", 0.5f);
            case "cable_amarillo": return Base("#e8c21c", 0.5f);
            case "cable_gris": return Base("#8a8f94", 0.5f);
            case "led_azul": return Emisivo("#3aa0ff", 3f);
            case "led_verde": return Emisivo("#28d05a", 3f);
            case "led_rojo": return Emisivo("#e0281f", 3f);
            case "led_ambar": return Emisivo("#ffb000", 3f);
        }
        throw new ArgumentException("material desconocido: " + nombre);
    }

    public static StandardMaterial3D Emisivo(string color, float energia) => new()
    {
        AlbedoColor = Hex(color), EmissionEnabled = true, Emission = Hex(color), EmissionEnergyMultiplier = energia,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
    };

    public static StandardMaterial3D Color3(string color, float rugosidad = 0.6f, float metal = 0f) => Base(color, rugosidad, metal);

    // ---------- texturas generadas ----------

    static ImageTexture TexturaAlfombra()
    {
        const int n = 256;
        var img = Image.CreateEmpty(n, n, true, Image.Format.Rgb8);
        var rnd = new Random(11);
        var ruido = new FastNoiseLite { Frequency = 0.05f, Seed = 2 };
        for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                var r = ruido.GetNoise2D(x, y) * 0.06f + (float)rnd.NextDouble() * 0.08f;
                // pequeño patrón de baldosa de alfombra (50x50 cm)
                var borde = (x % 128 < 2 || y % 128 < 2) ? -0.05f : 0f;
                var v = 0.36f + r + borde;
                img.SetPixel(x, y, new Color(v * 0.92f, v * 1.0f, v * 1.06f));
            }
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    static ImageTexture TexturaTecho()
    {
        const int n = 128;
        var img = Image.CreateEmpty(n, n, true, Image.Format.Rgb8);
        var rnd = new Random(5);
        for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                var v = 0.84f + (float)rnd.NextDouble() * 0.04f;
                if (x < 3 || y < 3) v = 0.78f;
                img.SetPixel(x, y, new Color(v, v, v * 0.98f));
            }
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>Losetas del piso técnico: dos por textura (la textura cubre 1,2 m), junta oscura y perforaciones.</summary>
    static ImageTexture TexturaLosetas()
    {
        const int n = 256;
        var img = Image.CreateEmpty(n, n, true, Image.Format.Rgb8);
        var rnd = new Random(17);
        for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                var v = 0.74f + (float)rnd.NextDouble() * 0.03f;
                int lx = x % 128, ly = y % 128;
                if (lx < 2 || ly < 2) v = 0.32f;
                // loseta perforada (ventilación) en una de cada cuatro
                if (x >= 128 && y < 128 && lx > 16 && lx < 112 && ly > 16 && ly < 112 && lx % 8 < 3 && ly % 8 < 3) v = 0.4f;
                img.SetPixel(x, y, new Color(v, v * 1.01f, v * 1.03f));
            }
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    static ImageTexture TexturaMadera()
    {
        const int n = 512;
        var img = Image.CreateEmpty(n, n, true, Image.Format.Rgb8);
        var ruido = new FastNoiseLite { Frequency = 0.02f, Seed = 9, FractalOctaves = 3 };
        var claro = Hex("#c79a6b"); var oscuro = Hex("#8f633e");
        for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                var w = ruido.GetNoise2D(x * 0.25f, y * 3f);
                var vetas = 0.5f + 0.5f * Mathf.Sin((y + w * 40f) * 0.18f);
                var t = Mathf.Clamp(vetas * 0.6f + w * 0.4f + 0.2f, 0, 1);
                img.SetPixel(x, y, oscuro.Lerp(claro, t));
            }
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>Contenido de las pantallas de los compañeros: tabla o gráfico de barras.</summary>
    public static ImageTexture Pantalla(string tipo, int semilla)
    {
        const int w = 512, h = 300;
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgb8);
        var rnd = new Random(semilla);
        if (tipo == "yo")
        {
            img.Fill(Hex("#0f4a5e"));
            for (var x = 0; x < w; x++)
            {
                var alto = (int)(200 - 60 * Mathf.Sin(x / 90f) - 30 * Mathf.Sin(x / 37f));
                img.FillRect(new Rect2I(x, alto, 1, h - alto), Hex("#0c3141"));
            }
            img.FillRect(new Rect2I(360, 60, 50, 50), Hex("#ff2e7e"));
            return ImageTexture.CreateFromImage(img);
        }
        if (tipo is "codigo" or "alertas")
        {
            // editor de código oscuro, o consola de alertas del SOC
            img.Fill(Hex(tipo == "codigo" ? "#1e1f29" : "#0d1117"));
            img.FillRect(new Rect2I(0, 0, w, 18), Hex(tipo == "codigo" ? "#2d2f3d" : "#3c096c"));
            string[] colores = tipo == "codigo" ? new[] { "#ff79c6", "#8be9fd", "#50fa7b", "#f1fa8c", "#bd93f9", "#6272a4" } : new[] { "#ff4d4d", "#ffb000", "#8be9fd", "#6c757d", "#50fa7b" };
            for (var y = 28; y < h - 8; y += 14)
            {
                var x = 12 + (tipo == "codigo" ? 18 * rnd.Next(4) : 0);
                if (tipo == "alertas") img.FillRect(new Rect2I(8, y, 6, 8), Hex(colores[rnd.Next(2)]));
                for (var k = 0; k < 1 + rnd.Next(4) && x < w - 30; k++)
                {
                    var largo = 20 + rnd.Next(90);
                    img.FillRect(new Rect2I(x + (tipo == "alertas" ? 12 : 0), y, Math.Min(largo, w - x - 20), 7), Hex(colores[rnd.Next(colores.Length)]));
                    x += largo + 8;
                }
            }
            return ImageTexture.CreateFromImage(img);
        }
        img.Fill(Hex("#f4f6f7"));
        img.FillRect(new Rect2I(0, 0, w, 22), Hex("#1b7a9a"));
        if (tipo == "tabla")
        {
            for (var y = 40; y < h; y += 16) img.FillRect(new Rect2I(10, y, w - 20, 1), Hex("#d0d5d8"));
            for (var x = 10; x < w; x += 80) img.FillRect(new Rect2I(x, 34, 1, h - 42), Hex("#d0d5d8"));
            for (var y = 44; y < h - 10; y += 16)
                for (var x = 16; x < w - 60; x += 80)
                    img.FillRect(new Rect2I(x, y, 20 + rnd.Next(40), 6), Hex("#7a8790"));
        }
        else
        {
            img.FillRect(new Rect2I(20, 40, w - 40, h - 60), Hex("#ffffff"));
            string[] c = { "#1b7a9a", "#ff2e7e", "#ffb44d", "#4fd69c" };
            for (var i = 0; i < 9; i++)
            {
                var bh = 30 + rnd.Next(160);
                img.FillRect(new Rect2I(50 + i * 48, h - 30 - bh, 30, bh), Hex(c[i % 4]));
            }
        }
        return ImageTexture.CreateFromImage(img);
    }

    /// <summary>Vista de Lima por el ventanal: cielo gris "panza de burro", cerros y edificios.</summary>
    public static ImageTexture VistaLima()
    {
        const int w = 2048, h = 640;
        var img = Image.CreateEmpty(w, h, true, Image.Format.Rgb8);
        var rnd = new Random(21);
        for (var y = 0; y < h; y++)
        {
            var t = y / (float)h;
            var c = Hex("#b9bec2").Lerp(Hex("#d9dcdc"), Mathf.Min(1, t / 0.7f)).Lerp(Hex("#e4e2dc"), Mathf.Max(0, (t - 0.7f) / 0.3f));
            img.FillRect(new Rect2I(0, y, w, 1), c);
        }
        for (var x = 0; x < w; x++)
        {
            var y0 = (int)(h * (0.5 + 0.1 * Math.Sin(x / 190.0) + 0.05 * Math.Sin(x / 57.0)));
            img.FillRect(new Rect2I(x, y0, 1, h - y0), Hex("#a59a8c"));
        }
        for (var capa = 0; capa < 3; capa++)
        {
            var x = -20;
            while (x < w)
            {
                var bw = 40 + rnd.Next(110);
                var bh = (int)(h * (0.18 + rnd.NextDouble() * (0.25 + capa * 0.12)));
                var y = h - bh;
                var tono = (150 + capa * 25 + rnd.Next(40) - capa * 50) / 255f;
                img.FillRect(new Rect2I(Math.Max(0, x), y, bw, bh), new Color(tono + 0.03f, tono + 0.015f, tono));
                var ventana = new Color(0.16f, 0.2f, 0.24f).Lerp(new Color(tono, tono, tono), 0.55f - capa * 0.12f);
                for (var fy = y + 8; fy < h - 6; fy += 12)
                    for (var fx = x + 5; fx < x + bw - 6; fx += 10)
                        if (rnd.NextDouble() > 0.15 && fx >= 0) img.FillRect(new Rect2I(fx, fy, 6, 7), ventana);
                x += bw + rnd.Next(12);
            }
        }
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }
}
