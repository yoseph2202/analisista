using System;
using System.Collections.Generic;
using Godot;

namespace Analisista.Game;

/// <summary>
/// Una persona de la oficina (Carla, Diego, Rosa, Luis, Ana) con el cuerpo de Quaternius (CC0).
/// Fase 1: poses de pie y sentado, respiración, mirada que sigue al jugador, giro hacia quien le habla
/// y gestos al conversar, todo procedural sobre el esqueleto. En la Fase 3 se suman animaciones
/// grabadas (caminar, sentarse, teclear) con AnimationTree.
/// </summary>
public partial class Persona : Node3D
{
    public sealed record Config(string Cuerpo, Vector3 Tono, string Pelo, string ColorPelo, string Camisa, string Pantalon, string Zapatos,
        float Alto, bool Barba = false, bool MangaCorta = false);

    /// <summary>Mismo aspecto que en el juego HTML (PERSONAS en oficina3d.js).</summary>
    public static readonly Dictionary<string, Config> Aspecto = new()
    {
        ["carla"] = new("persona_mujer", new(1.45f, 1.3f, 1.22f), "Hair_Long", "#4a3328", "#8c2f4f", "#24262d", "#141414", 1.64f),
        ["diego"] = new("persona_hombre", new(1.12f, 1.0f, 0.94f), "Hair_SimpleParted", "#2a211c", "#5d8fb0", "#4b4a44", "#2b1d14", 1.74f, Barba: true),
        ["rosa"] = new("persona_mujer", new(1.3f, 1.16f, 1.08f), "Hair_Buns", "#3a2416", "#e6e0d2", "#3b3f4a", "#1a1a1a", 1.58f),
        ["luis"] = new("persona_hombre", new(0.78f, 0.7f, 0.66f), "Hair_Buzzed", "#1a1410", "#465a3a", "#2a2d35", "#151515", 1.7f, MangaCorta: true),
        ["ana"] = new("persona_mujer", new(1.55f, 1.4f, 1.32f), "Hair_Long", "#7a5232", "#6a4c8c", "#2b2f3a", "#2a1a12", 1.6f),
    };

    static readonly Dictionary<string, string> Ropa = new();
    static Persona()
    {
        foreach (var b in new[] { "spine_01", "spine_02", "spine_03", "clavicle_l", "clavicle_r", "upperarm_l", "upperarm_r", "lowerarm_l", "lowerarm_r" }) Ropa[b] = "camisa";
        foreach (var b in new[] { "pelvis", "thigh_l", "thigh_r", "calf_l", "calf_r" }) Ropa[b] = "pantalon";
        foreach (var b in new[] { "foot_l", "foot_r", "ball_l", "ball_r", "ball_leaf_l", "ball_leaf_r" }) Ropa[b] = "zapatos";
    }

    public string Clave = "";
    public bool Sentado;
    /// <summary>A quién mirar (normalmente la cámara del jugador).</summary>
    public Node3D? Objetivo;
    /// <summary>True mientras esta persona está hablando en un diálogo.</summary>
    public bool Hablando;
    /// <summary>True mientras conversa con el jugador (se gira hacia él).</summary>
    public bool EnConversacion;

    Node3D _raiz = null!;          // espacio del modelo: la persona mira hacia +Z aquí
    Skeleton3D? _esq;
    float _giroBase;
    float _fase;
    float _t;
    float _gesto;                  // 0..1, mezcla suave del gesto al hablar
    float _mirarY, _mirarX;        // giro actual de la cabeza
    readonly Dictionary<int, Quaternion> _base = new();
    int _pelvis = -1, _spine2 = -1, _spine3 = -1, _cuello = -1, _cabeza = -1, _brazoD = -1, _anteD = -1, _brazoI = -1, _anteI = -1, _manoD = -1, _manoI = -1;

    public static Persona Crear(string clave, Vector3 pos, float rot, bool sentado)
    {
        var p = new Persona { Clave = clave, Sentado = sentado, Name = clave, Position = pos, Rotation = new Vector3(0, rot, 0) };
        p._giroBase = rot;
        p._fase = (float)new Random(clave.GetHashCode()).NextDouble() * 6;
        return p;
    }

    public override void _Ready()
    {
        _raiz = new Node3D { Name = "Modelo", Rotation = new Vector3(0, Mathf.Pi, 0) };
        AddChild(_raiz);
        // colisión y zona para hablar con E
        if (!Sentado) Oficina.Solido(this, new Vector3(0.5f, 1.7f, 0.5f), new Vector3(0, 0.85f, 0));
        Oficina.Usable(this, Clave, Sentado ? new Vector3(0.7f, 1.3f, 0.8f) : new Vector3(0.6f, 1.75f, 0.6f), new Vector3(0, Sentado ? 0.8f : 0.88f, 0));
        try { Vestir(Aspecto[Clave]); }
        catch (Exception ex) { GD.PushWarning($"No pude cargar a {Clave}: {ex.Message}"); }
    }

    const string Modelos = "res://assets/models/original-extracted/";

    void Vestir(Config cfg)
    {
        var modelo = GD.Load<PackedScene>(Modelos + cfg.Cuerpo + ".glb").Instantiate<Node3D>();
        _raiz.AddChild(modelo);
        _esq = Buscar<Skeleton3D>(modelo) ?? throw new InvalidOperationException("sin esqueleto");
        // altura: se escala todo el modelo para que mida lo mismo que en el HTML
        var alto = AltoMallas(modelo);
        modelo.Scale = Vector3.One * (cfg.Alto / alto.Size.Y);
        modelo.Position = new Vector3(0, -alto.Position.Y * modelo.Scale.Y, 0);

        // pelo (y barba) pegados al hueso de la cabeza, calculado en la pose de descanso
        var cabeza = _esq.FindBone("Head");
        foreach (var nombre in cfg.Barba ? new[] { cfg.Pelo, "Hair_Beard" } : new[] { cfg.Pelo })
        {
            var ps = GD.Load<PackedScene>(Modelos + "pelo_" + nombre + ".glb");
            if (ps is null || cabeza < 0) continue;
            var pelo = ps.Instantiate<Node3D>();
            var unido = new BoneAttachment3D { BoneName = "Head" };
            _esq.AddChild(unido);
            unido.AddChild(pelo);
            var huesoMundo = _esq.GlobalTransform * _esq.GetBoneGlobalRest(cabeza);
            pelo.Transform = huesoMundo.AffineInverse() * modelo.GlobalTransform;
            foreach (var mi in Mallas(pelo))
            {
                var m = (mi.GetActiveMaterial(0)?.Duplicate() as StandardMaterial3D) ?? new StandardMaterial3D();
                m.AlbedoColor = Materiales.Hex(cfg.ColorPelo);
                m.Roughness = 0.75f;
                mi.MaterialOverride = m;
            }
        }

        foreach (var mi in Mallas(modelo))
        {
            mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
            if (mi.Name.ToString().Contains("Eyebrows"))
            {
                var m = (mi.GetActiveMaterial(0)?.Duplicate() as StandardMaterial3D) ?? new StandardMaterial3D();
                m.AlbedoColor = Materiales.Hex(cfg.ColorPelo);
                mi.MaterialOverride = m;
            }
            else if (mi.Name.ToString().ToLowerInvariant().Contains("superhero")) PintarRopa(mi, cfg);
        }

        foreach (var (n, i) in new[] { ("pelvis", 0), ("spine_02", 1), ("spine_03", 2), ("neck_01", 3), ("Head", 4), ("upperarm_r", 5), ("lowerarm_r", 6), ("upperarm_l", 7), ("lowerarm_l", 8), ("hand_r", 9), ("hand_l", 10) })
        {
            var b = _esq.FindBone(n);
            switch (i)
            {
                case 0: _pelvis = b; break; case 1: _spine2 = b; break; case 2: _spine3 = b; break; case 3: _cuello = b; break;
                case 4: _cabeza = b; break; case 5: _brazoD = b; break; case 6: _anteD = b; break; case 7: _brazoI = b; break;
                case 8: _anteI = b; break; case 9: _manoD = b; break; case 10: _manoI = b; break;
            }
        }
        Posar();
        if (Sentado && _pelvis >= 0)
        {
            // sentar la cadera sobre la silla (0,56 m)
            var y = (_esq.GlobalTransform * _esq.GetBoneGlobalPose(_pelvis)).Origin.Y - GlobalPosition.Y;
            modelo.Position += new Vector3(0, 0.56f - y, 0);
            _raiz.Position = new Vector3(0, 0, -0.06f);   // un poco hacia el escritorio
        }
        for (var b = 0; b < _esq.GetBoneCount(); b++) _base[b] = _esq.GetBonePoseRotation(b);
    }

    /// <summary>Pinta camisa, pantalón y zapatos según qué hueso mueve cada vértice.</summary>
    void PintarRopa(MeshInstance3D mi, Config cfg)
    {
        var original = mi.Mesh;
        var skin = mi.Skin;
        var matOrig = mi.GetActiveMaterial(0) as StandardMaterial3D;
        var nueva = new ArrayMesh();
        var pies = new Dictionary<string, List<Vector3>> { ["l"] = new(), ["r"] = new() };
        for (var s = 0; s < original.GetSurfaceCount(); s++)
        {
            var arr = original.SurfaceGetArrays(s);
            var verts = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var huesos = arr[(int)Mesh.ArrayType.Bones].AsInt32Array();
            var pesos = arr[(int)Mesh.ArrayType.Weights].AsFloat32Array();
            var n = verts.Length;
            var porVert = n > 0 ? huesos.Length / n : 4;
            var col = new Color[n];
            for (var v = 0; v < n; v++)
            {
                float r = 0, g = 0, bz = 0, pieL = 0, pieR = 0;
                for (var k = 0; k < porVert; k++)
                {
                    var idx = huesos[v * porVert + k];
                    var w = pesos[v * porVert + k];
                    if (w <= 0) continue;
                    var nombre = NombreBind(skin, idx);
                    if (nombre.StartsWith("foot_") || nombre.StartsWith("ball_")) { if (nombre.EndsWith("_l")) pieL += w; else pieR += w; }
                    if (cfg.MangaCorta && nombre.StartsWith("lowerarm")) continue;
                    if (!Ropa.TryGetValue(nombre, out var grupo)) continue;
                    if (grupo == "camisa") r += w; else if (grupo == "pantalon") g += w; else bz += w;
                }
                col[v] = new Color(Suave(r), Suave(g), Suave(bz));
                if (pieL > 0.5f) pies["l"].Add(verts[v]);
                if (pieR > 0.5f) pies["r"].Add(verts[v]);
            }
            arr[(int)Mesh.ArrayType.Color] = col;
            var (vs, ns) = SuavizarTela(verts, arr[(int)Mesh.ArrayType.Normal].AsVector3Array(), arr[(int)Mesh.ArrayType.Index].AsInt32Array(), col);
            arr[(int)Mesh.ArrayType.Vertex] = vs;
            arr[(int)Mesh.ArrayType.Normal] = ns;
            // los canales extra de UV del modelo original no se usan: se quitan para no declarar su formato
            foreach (var c in new[] { Mesh.ArrayType.Custom0, Mesh.ArrayType.Custom1, Mesh.ArrayType.Custom2, Mesh.ArrayType.Custom3 }) arr[(int)c] = default;
            var flags = porVert == 8 ? Mesh.ArrayFormat.FlagUse8BoneWeights : 0;
            nueva.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr, null, null, flags);
            var sh = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/persona.gdshader") };
            if (matOrig?.AlbedoTexture is { } at) sh.SetShaderParameter("piel_tex", at);
            if (matOrig?.NormalTexture is { } nt) sh.SetShaderParameter("normal_tex", nt); else sh.SetShaderParameter("usa_normal", false);
            sh.SetShaderParameter("tono", cfg.Tono);
            sh.SetShaderParameter("camisa", Materiales.Hex(cfg.Camisa));
            sh.SetShaderParameter("pantalon", Materiales.Hex(cfg.Pantalon));
            sh.SetShaderParameter("zapatos", Materiales.Hex(cfg.Zapatos));
            nueva.SurfaceSetMaterial(s, sh);
        }
        mi.Mesh = nueva;
        mi.Skin = skin;
        foreach (var (lado, puntos) in pies) CrearZapato(mi, skin, "foot_" + lado, puntos, cfg);
    }

    /// <summary>
    /// Zapato de verdad (geometría), porque pintar el pie dejaba ver los dedos. Se arma alrededor de los
    /// vértices del pie en la pose de descanso: secciones redondeadas de talón a punta, con suela.
    /// Va pegado al hueso del pie, así que sigue cualquier pose o animación.
    /// </summary>
    void CrearZapato(MeshInstance3D cuerpo, Skin? skin, string hueso, List<Vector3> puntos, Config cfg)
    {
        if (puntos.Count < 20 || _esq is null) return;
        var bind = -1;
        for (var i = 0; skin is not null && i < skin.GetBindCount(); i++)
            if (NombreBind(skin, i) == hueso) { bind = i; break; }
        if (bind < 0) return;
        float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
        foreach (var p in puntos)
        {
            x0 = Mathf.Min(x0, p.X); x1 = Mathf.Max(x1, p.X); y0 = Mathf.Min(y0, p.Y); y1 = Mathf.Max(y1, p.Y);
            z0 = Mathf.Min(z0, p.Z); z1 = Mathf.Max(z1, p.Z);
        }
        var largo = z1 - z0;                    // talón (z0) → punta (z1): el modelo mira hacia +Z
        var margen = 0.008f;
        var tope = y0 + Mathf.Min(y1 - y0, largo * 0.36f);
        const int N = 18;                        // secciones a lo largo
        const int M = 20;                        // puntos por sección
        var ancho = new float[N]; var centro = new float[N]; var alto = new float[N];
        for (var i = 0; i < N; i++)
        {
            float za = z0 + largo * i / N, zb = z0 + largo * (i + 1) / N, mn = float.MaxValue, mx = float.MinValue, my = y0;
            foreach (var p in puntos)
                if (p.Z >= za - 0.004f && p.Z <= zb + 0.004f) { mn = Mathf.Min(mn, p.X); mx = Mathf.Max(mx, p.X); my = Mathf.Max(my, p.Y); }
            if (mn > mx) { mn = x0; mx = x1; }
            ancho[i] = (mx - mn) / 2 + margen; centro[i] = (mx + mn) / 2; alto[i] = Mathf.Min(my, tope) + margen * 0.8f;
        }
        // suavizar perfiles
        for (var pasada = 0; pasada < 2; pasada++)
            for (var i = 1; i < N - 1; i++) { ancho[i] = (ancho[i - 1] + 2 * ancho[i] + ancho[i + 1]) / 4; alto[i] = (alto[i - 1] + 2 * alto[i] + alto[i + 1]) / 4; }

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var suela = new Color(0.08f, 0.075f, 0.07f);
        var cuero = Materiales.Hex(cfg.Zapatos);
        var anillos = new List<Vector3[]>();
        var piso = y0 - 0.006f;
        for (var i = 0; i <= N; i++)
        {
            var u = (float)i / N;
            var k = Mathf.Clamp(i, 0, N - 1);
            // punta y talón redondeados
            var red = u > 0.82f ? Mathf.Sqrt(Mathf.Max(0.12f, 1 - Mathf.Pow((u - 0.82f) / 0.18f, 2))) : u < 0.1f ? Mathf.Sqrt(Mathf.Max(0.05f, 1 - Mathf.Pow((0.1f - u) / 0.1f, 2))) : 1f;
            var a = ancho[k] * (0.55f + 0.45f * red);
            var arriba = piso + (alto[k] - piso) * (0.45f + 0.55f * red);
            var b = (arriba - piso) / 2;
            var cy = piso + b;
            var z = z0 - margen * 0.7f + (largo + margen * 1.7f) * u;
            var anillo = new Vector3[M];
            for (var j = 0; j < M; j++)
            {
                var t = Mathf.Tau * j / M;
                float c = Mathf.Cos(t), sn = Mathf.Sin(t);
                var px = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2f / 3.2f) * a;
                var py = Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(sn), 2f / (sn < 0 ? 6f : 2.6f)) * b;   // base plana, empeine redondo
                anillo[j] = new Vector3(centro[k] + px, cy + py, z);
            }
            anillos.Add(anillo);
        }
        void Tri(Vector3 p1, Vector3 p2, Vector3 p3)
        {
            foreach (var p in new[] { p1, p2, p3 })
            {
                st.SetColor(p.Y < piso + 0.011f ? suela : cuero);
                st.AddVertex(p);
            }
        }
        for (var i = 0; i < anillos.Count - 1; i++)
            for (var j = 0; j < M; j++)
            {
                var j2 = (j + 1) % M;
                Tri(anillos[i][j], anillos[i + 1][j], anillos[i + 1][j2]);
                Tri(anillos[i][j], anillos[i + 1][j2], anillos[i][j2]);
            }
        // tapas (talón y punta)
        foreach (var (anillo, haciaAtras) in new[] { (anillos[0], true), (anillos[^1], false) })
        {
            var c = Vector3.Zero; foreach (var p in anillo) c += p; c /= M;
            for (var j = 0; j < M; j++)
            {
                var j2 = (j + 1) % M;
                if (haciaAtras) Tri(c, anillo[j2], anillo[j]); else Tri(c, anillo[j], anillo[j2]);
            }
        }
        st.GenerateNormals();
        var malla = st.Commit();
        var mat = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.38f, MetallicSpecular = 0.6f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        var zapato = new MeshInstance3D { Name = "Zapato_" + hueso, Mesh = malla, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.On };
        var unido = new BoneAttachment3D { BoneName = hueso };
        _esq.AddChild(unido);
        unido.AddChild(zapato);
        // vértice en espacio de la malla → espacio del hueso (pose de unión); la malla cuelga del esqueleto
        zapato.Transform = skin!.GetBindPose(bind) * (_esq.GlobalTransform.AffineInverse() * cuerpo.GlobalTransform);
    }

    /// <summary>
    /// La tela no marca músculos ni curvas como la piel: se alisa la superficie donde hay ropa
    /// (suavizado de Laplace sobre vértices soldados por posición, para no abrir costuras de UV).
    /// </summary>
    static (Vector3[], Vector3[]) SuavizarTela(Vector3[] v, Vector3[] normales, int[] idx, Color[] col)
    {
        var n = v.Length;
        var grupo = new int[n];
        var mapa = new Dictionary<(int, int, int), int>();
        var reps = new List<int>();
        for (var i = 0; i < n; i++)
        {
            var k = ((int)MathF.Round(v[i].X * 20000), (int)MathF.Round(v[i].Y * 20000), (int)MathF.Round(v[i].Z * 20000));
            if (!mapa.TryGetValue(k, out var g)) { g = reps.Count; mapa[k] = g; reps.Add(i); }
            grupo[i] = g;
        }
        var G = reps.Count;
        var vecinos = new HashSet<int>[G];
        for (var g = 0; g < G; g++) vecinos[g] = new HashSet<int>();
        for (var t = 0; t + 2 < idx.Length; t += 3)
            for (var e = 0; e < 3; e++)
            {
                int a = grupo[idx[t + e]], b = grupo[idx[t + (e + 1) % 3]];
                if (a != b) { vecinos[a].Add(b); vecinos[b].Add(a); }
            }
        var pos = new Vector3[G];
        var peso = new float[G];
        for (var g = 0; g < G; g++)
        {
            pos[g] = v[reps[g]];
            var c = col[reps[g]];
            // torso y piernas se alisan; zapatos no (van tapados)
            peso[g] = Mathf.Clamp(c.R + c.G * 0.7f, 0, 1);
        }
        var tmp = new Vector3[G];
        for (var it = 0; it < 20; it++)
        {
            for (var g = 0; g < G; g++)
            {
                if (peso[g] <= 0 || vecinos[g].Count == 0) { tmp[g] = pos[g]; continue; }
                var m = Vector3.Zero;
                foreach (var o in vecinos[g]) m += pos[o];
                m /= vecinos[g].Count;
                // Taubin: un paso hacia el promedio y otro hacia afuera, para no encoger la ropa
                var f = (it % 2 == 0 ? 0.5f : -0.53f) * peso[g];
                tmp[g] = pos[g] + (m - pos[g]) * f;
            }
            (pos, tmp) = (tmp, pos);
        }
        // normales nuevas (por grupo, ponderadas por área) para que la luz tampoco marque los músculos
        var ng = new Vector3[G];
        for (var t = 0; t + 2 < idx.Length; t += 3)
        {
            int a = grupo[idx[t]], b = grupo[idx[t + 1]], c = grupo[idx[t + 2]];
            var cara = (pos[b] - pos[a]).Cross(pos[c] - pos[a]);
            ng[a] += cara; ng[b] += cara; ng[c] += cara;
        }
        var r = new Vector3[n];
        var rn = new Vector3[n];
        for (var i = 0; i < n; i++)
        {
            var g = grupo[i];
            r[i] = pos[g];
            var nueva = ng[g].LengthSquared() > 0 ? ng[g].Normalized() : normales[i];
            // el triángulo puede venir con el otro orden: se respeta el sentido de la normal original
            if (nueva.Dot(normales[i]) < 0) nueva = -nueva;
            rn[i] = normales[i].Lerp(nueva, peso[g]).Normalized();
        }
        return (r, rn);
    }

    string NombreBind(Skin? skin, int idx)
    {
        if (skin is null || idx >= skin.GetBindCount()) return _esq!.GetBoneName(idx);
        var n = skin.GetBindName(idx).ToString();
        if (!string.IsNullOrEmpty(n)) return n;
        var b = skin.GetBindBone(idx);
        return b >= 0 ? _esq!.GetBoneName(b) : "";
    }

    static float Suave(float x) => Mathf.SmoothStep(0.35f, 0.65f, x);

    // ---------- poses ----------

    /// <summary>Gira un hueso (en el espacio del modelo) manteniendo su posición.</summary>
    void RotarModelo(int b, Quaternion q)
    {
        if (b < 0 || _esq is null) return;
        var m = (_raiz.GlobalTransform.AffineInverse() * _esq.GlobalTransform).Basis.Orthonormalized();
        var qEsq = m.Inverse() * new Basis(q) * m;
        var g = _esq.GetBoneGlobalPose(b);
        var nuevo = new Transform3D(qEsq * g.Basis, g.Origin);
        var padre = _esq.GetBoneParent(b);
        var local = padre >= 0 ? _esq.GetBoneGlobalPose(padre).AffineInverse() * nuevo : nuevo;
        _esq.SetBonePoseRotation(b, local.Basis.Orthonormalized().GetRotationQuaternion());
    }

    /// <summary>Apunta un hueso hacia su hijo en la dirección dada (apuntar() del HTML).</summary>
    void Apuntar(string hueso, string hijo, Vector3 dir)
    {
        if (_esq is null) return;
        int a = _esq.FindBone(hueso), b = _esq.FindBone(hijo);
        if (a < 0 || b < 0) return;
        var m = (_raiz.GlobalTransform.AffineInverse() * _esq.GlobalTransform).Basis.Orthonormalized();
        var actual = (m * (_esq.GetBoneGlobalPose(b).Origin - _esq.GetBoneGlobalPose(a).Origin)).Normalized();
        var meta = dir.Normalized();
        if (actual.Dot(meta) > 0.9999f) return;
        RotarModelo(a, new Quaternion(actual, meta));
    }

    /// <summary>Pose de pie o sentada (posar() del HTML). La persona mira hacia +Z; X+ es su izquierda.</summary>
    void Posar()
    {
        foreach (var (l, s) in new[] { ("l", 1f), ("r", -1f) })
        {
            if (Sentado)
            {
                Apuntar("upperarm_" + l, "lowerarm_" + l, new(s * 0.18f, -0.85f, 0.35f));
                Apuntar("lowerarm_" + l, "hand_" + l, new(-s * 0.15f, -0.05f, 1));
                Apuntar("thigh_" + l, "calf_" + l, new(s * 0.12f, -0.05f, 1));
                Apuntar("calf_" + l, "foot_" + l, new(s * 0.04f, -1, 0.12f));
                Apuntar("foot_" + l, "ball_" + l, new(0, -0.2f, 1));
            }
            else
            {
                Apuntar("upperarm_" + l, "lowerarm_" + l, new(s * 0.16f, -1, 0.02f));
                Apuntar("lowerarm_" + l, "hand_" + l, new(s * 0.05f, -1, 0.18f));
                Apuntar("hand_" + l, "middle_01_" + l, new(s * 0.05f, -1, 0.1f));
            }
        }
    }

    // ---------- animación procedural ----------

    public override void _Process(double delta)
    {
        if (_esq is null || _base.Count == 0) return;
        var dt = (float)delta;
        _t += dt;
        foreach (var b in new[] { _pelvis, _spine2, _spine3, _cuello, _cabeza, _brazoD, _anteD, _brazoI, _anteI, _manoD, _manoI })
            if (b >= 0) _esq.SetBonePoseRotation(b, _base[b]);

        _gesto = Mathf.MoveToward(_gesto, Hablando ? 1 : 0, dt * 2.5f);
        var t = _t + _fase;

        // girar el cuerpo hacia el jugador mientras conversan (solo de pie)
        var metaGiro = _giroBase;
        var objetivo = Objetivo?.GlobalPosition ?? GlobalPosition;
        var hacia = objetivo - GlobalPosition;
        if (EnConversacion && !Sentado && hacia.Length() < 4)
            metaGiro = Mathf.Atan2(-hacia.X, -hacia.Z);   // la persona mira hacia -Z local
        var giro = Mathf.LerpAngle(Rotation.Y, metaGiro, Mathf.Min(1, dt * 3f));
        Rotation = new Vector3(0, giro, 0);

        // respiración y balanceo suave
        RotarModelo(_spine2, new Quaternion(Vector3.Right, Mathf.Sin(t * 1.6f) * 0.018f));
        if (!Sentado) RotarModelo(_pelvis, new Quaternion(Vector3.Forward, Mathf.Sin(t * 0.45f) * 0.012f));

        // gesto al hablar: brazo derecho que acompaña, un poco de torso
        if (_gesto > 0.001f)
        {
            var k = _gesto;
            RotarModelo(_spine3, new Quaternion(Vector3.Up, Mathf.Sin(t * 1.3f) * 0.05f * k));
            if (!Sentado)
            {
                RotarModelo(_brazoD, new Quaternion(Vector3.Right, -0.35f * k + Mathf.Sin(t * 2.2f) * 0.08f * k));
                RotarModelo(_anteD, new Quaternion(Vector3.Right, -0.9f * k + Mathf.Sin(t * 3.1f) * 0.18f * k));
                RotarModelo(_manoD, new Quaternion(Vector3.Forward, Mathf.Sin(t * 2.7f) * 0.25f * k));
                RotarModelo(_anteI, new Quaternion(Vector3.Right, -0.25f * k + Mathf.Sin(t * 2.4f + 1) * 0.06f * k));
            }
        }
        else if (Sentado)
        {
            // teclear: manos que se mueven un poco
            RotarModelo(_manoD, new Quaternion(Vector3.Right, Mathf.Sin(t * 9f) * 0.06f));
            RotarModelo(_manoI, new Quaternion(Vector3.Right, Mathf.Sin(t * 8.3f + 2) * 0.06f));
        }

        // mirada: cabeza y cuello siguen al jugador cuando está cerca (con límites naturales)
        float metaY = 0, metaX = 0;
        if (Objetivo is not null && _cabeza >= 0)
        {
            var cab = _esq.GlobalTransform * _esq.GetBoneGlobalPose(_cabeza).Origin;
            var d = _raiz.GlobalTransform.Basis.Inverse() * (Objetivo.GlobalPosition - cab);
            if (d.Length() < 4.5f && d.Z > -0.2f)
            {
                metaY = Mathf.Clamp(Mathf.Atan2(d.X, d.Z), -1.0f, 1.0f);
                metaX = Mathf.Clamp(-Mathf.Atan2(d.Y, new Vector2(d.X, d.Z).Length()), -0.35f, 0.35f);
            }
        }
        _mirarY = Mathf.Lerp(_mirarY, metaY, Mathf.Min(1, dt * 4));
        _mirarX = Mathf.Lerp(_mirarX, metaX, Mathf.Min(1, dt * 4));
        var asiente = _gesto * Mathf.Sin(t * 5.2f) * 0.035f;
        RotarModelo(_cuello, new Quaternion(Vector3.Up, _mirarY * 0.4f) * new Quaternion(Vector3.Right, _mirarX * 0.3f));
        RotarModelo(_cabeza, new Quaternion(Vector3.Up, _mirarY * 0.6f) * new Quaternion(Vector3.Right, _mirarX * 0.7f + asiente));
    }

    /// <summary>Punto de la cara, para el retrato en vivo del diálogo.</summary>
    public Vector3 PuntoCara()
    {
        if (_esq is null || _cabeza < 0) return GlobalPosition + Vector3.Up * 1.55f;
        return _esq.GlobalTransform * _esq.GetBoneGlobalPose(_cabeza).Origin + Vector3.Up * 0.08f;
    }

    public Vector3 Frente => _raiz.GlobalTransform.Basis.Z.Normalized();

    // ---------- utilidades ----------

    static T? Buscar<T>(Node n) where T : class
    {
        if (n is T t) return t;
        foreach (var h in n.GetChildren())
            if (Buscar<T>(h) is { } x) return x;
        return null;
    }

    static IEnumerable<MeshInstance3D> Mallas(Node n)
    {
        if (n is MeshInstance3D mi) yield return mi;
        foreach (var h in n.GetChildren())
            foreach (var x in Mallas(h)) yield return x;
    }

    static Aabb AltoMallas(Node3D raiz)
    {
        Aabb? total = null;
        void Rec(Node n, Transform3D t)
        {
            var tt = n is Node3D n3 && n != raiz ? t * n3.Transform : t;
            if (n is MeshInstance3D mi && mi.Mesh is not null && mi.Name.ToString().ToLowerInvariant().Contains("superhero"))
            {
                var a = tt * mi.Mesh.GetAabb();
                total = total is null ? a : total.Value.Merge(a);
            }
            foreach (var h in n.GetChildren()) Rec(h, tt);
        }
        Rec(raiz, Transform3D.Identity);
        return total ?? new Aabb(Vector3.Zero, new Vector3(1, 1.7f, 1));
    }
}
