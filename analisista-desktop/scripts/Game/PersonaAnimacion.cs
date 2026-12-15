using System;
using System.Collections.Generic;
using Godot;

namespace Analisista.Game;

/// <summary>
/// Fase 3: animaciones grabadas en clips y mezcladas con AnimationTree.
///
/// Los clips se generan para el esqueleto de CADA persona (Quaternius Universal Base Characters) a
/// partir de poses construidas con cinemática inversa en el propio esqueleto, así que no hace falta
/// retargeting y no se deforma el cuerpo (solo se giran huesos, con sus largos originales).
///
/// Caminar no patina: en el ciclo, el pie apoyado retrocede a velocidad constante S/T respecto de la
/// cadera; si la persona avanza exactamente a <see cref="VelocidadPaso"/> (= S/T en metros del mundo),
/// el pie queda quieto en el piso. Con otra velocidad, el clip se acelera o frena en la misma proporción.
///
/// Clips: de_pie, hablar_de_pie, caminar, sentado, teclear, hablar_sentado.
/// </summary>
public partial class Persona
{
    static readonly string[] HuesosAnim =
    {
        "pelvis", "spine_01", "spine_02", "spine_03", "neck_01", "Head",
        "clavicle_l", "upperarm_l", "lowerarm_l", "hand_l", "clavicle_r", "upperarm_r", "lowerarm_r", "hand_r",
        "thigh_l", "calf_l", "foot_l", "ball_l", "thigh_r", "calf_r", "foot_r", "ball_r",
    };

    AnimationPlayer? _player;
    AnimationTree? _arbol;
    AnimationNodeStateMachinePlayback? _playback;
    readonly Dictionary<string, int> _idx = new();
    Basis _m;            // rotación esqueleto → espacio del modelo (_raiz)
    float _escala = 1;   // metros del mundo por unidad del esqueleto
    float _hablarMezcla;

    /// <summary>Velocidad (m/s en el mundo) a la que el ciclo de caminar no patina.</summary>
    public float VelocidadPaso { get; private set; } = 1.1f;
    /// <summary>Velocidad con la que se está moviendo ahora (la pone quien la mueve).</summary>
    public float Velocidad { get; set; }

    const float PeriodoPaso = 1.05f;
    public static bool Depurar;

    int H(string n) => _idx.TryGetValue(n, out var i) ? i : (_idx[n] = _esq!.FindBone(n));
    Vector3 P(string n) => _esq!.GetBoneGlobalPose(H(n)).Origin;
    Vector3 ArribaS => (_m.Inverse() * Vector3.Up).Normalized();
    Vector3 AdelanteS => (_m.Inverse() * Vector3.Back).Normalized();   // el modelo mira hacia +Z
    Vector3 IzquierdaS => (_m.Inverse() * Vector3.Right).Normalized();

    void ApuntarS(string a, string b, Vector3 dirS) => Apuntar(a, b, _m * dirS);

    void PoseDescanso()
    {
        for (var b = 0; b < _esq!.GetBoneCount(); b++) _esq.ResetBonePose(b);
    }

    /// <summary>Cinemática inversa de dos huesos (muslo-pantorrilla o brazo-antebrazo), en espacio del esqueleto.</summary>
    void IK2(string a, string b, string c, Vector3 objetivo, Vector3 polo)
    {
        var pa = P(a);
        float la = (P(b) - pa).Length(), lb = (P(c) - P(b)).Length();
        var d = objetivo - pa;
        var dist = Mathf.Clamp(d.Length(), 0.05f * (la + lb), (la + lb) * 0.999f);
        var dn = d.Normalized();
        var cosA = Mathf.Clamp((la * la + dist * dist - lb * lb) / (2 * la * dist), -1, 1);
        var A = Mathf.Acos(cosA);
        var pol = polo - dn * polo.Dot(dn);
        pol = pol.LengthSquared() < 1e-6f ? AdelanteS : pol.Normalized();
        var codo = pa + (dn * Mathf.Cos(A) + pol * Mathf.Sin(A)) * la;
        ApuntarS(a, b, codo - pa);
        ApuntarS(b, c, pa + dn * dist - P(b));
    }

    void MoverPelvis(Vector3 deltaS)
    {
        var p = H("pelvis");
        var padre = _esq!.GetBoneParent(p);
        var bas = padre >= 0 ? _esq.GetBoneGlobalPose(padre).Basis : Basis.Identity;
        _esq.SetBonePosePosition(p, _esq.GetBoneRest(p).Origin + bas.Inverse() * deltaS);
    }

    // ---------- poses por clip (t en segundos dentro del ciclo) ----------

    void PoseDePie(float t, float T)
    {
        Sentado = false;
        Posar();
        var w = Mathf.Tau / T;
        RotarModelo(H("spine_02"), new Quaternion(Vector3.Right, Mathf.Sin(w * t * 2) * 0.02f));
        RotarModelo(H("pelvis"), new Quaternion(Vector3.Forward, Mathf.Sin(w * t) * 0.012f));
        RotarModelo(H("neck_01"), new Quaternion(Vector3.Up, Mathf.Sin(w * t) * 0.03f));
    }

    void PoseHablarDePie(float t, float T)
    {
        PoseDePie(t, T);
        var w = Mathf.Tau / T;
        RotarModelo(H("spine_03"), new Quaternion(Vector3.Up, Mathf.Sin(w * t) * 0.06f));
        RotarModelo(H("upperarm_r"), new Quaternion(Vector3.Right, -0.38f + Mathf.Sin(w * t * 2) * 0.08f));
        RotarModelo(H("lowerarm_r"), new Quaternion(Vector3.Right, -0.95f + Mathf.Sin(w * t * 3) * 0.2f));
        RotarModelo(H("hand_r"), new Quaternion(Vector3.Forward, Mathf.Sin(w * t * 3) * 0.25f));
        RotarModelo(H("upperarm_l"), new Quaternion(Vector3.Right, -0.12f + Mathf.Sin(w * t * 2 + 1) * 0.05f));
        RotarModelo(H("lowerarm_l"), new Quaternion(Vector3.Right, -0.35f + Mathf.Sin(w * t * 2 + 1) * 0.1f));
        RotarModelo(H("Head"), new Quaternion(Vector3.Right, Mathf.Sin(w * t * 5) * 0.03f));
    }

    float _altoCadera, _altoTobillo, _largoPie, _zancada, _piso, _altoBola;
    Vector3 _dirPieReposo;

    void MedirPiernas()
    {
        PoseDescanso();
        var up = ArribaS;
        _piso = Mathf.Min(P("ball_l").Dot(up), P("foot_l").Dot(up)) - 0.03f;
        _altoCadera = P("thigh_l").Dot(up) - _piso;
        _altoTobillo = P("foot_l").Dot(up) - _piso;
        _largoPie = (P("ball_l") - P("foot_l")).Length();
        _altoBola = P("ball_l").Dot(up) - _piso;
        _dirPieReposo = (P("ball_l") - P("foot_l")).Normalized();
        // largo de un ciclo completo (dos pasos), sin estirar la pierna más del 96 %
        var pierna = (P("calf_l") - P("thigh_l")).Length() + (P("foot_l") - P("calf_l")).Length();
        var vertical = _altoCadera * (1 - 0.075f) - _altoTobillo;
        var horizontal = Mathf.Sqrt(Mathf.Max(0.01f, Mathf.Pow(pierna * 0.985f, 2) - vertical * vertical));
        _zancada = Mathf.Min(_altoCadera * 1.38f, horizontal * 2 / 0.6f);
        VelocidadPaso = _zancada * _escala / PeriodoPaso;
    }

    void PoseCaminar(float t, float T)
    {
        Sentado = false;
        Posar();
        var p = t / T;
        var up = ArribaS; var fw = AdelanteS; var lf = IzquierdaS;
        // cadera: baja un poco para que la rodilla nunca quede trabada, y sube en cada apoyo medio
        var bajada = _altoCadera * (0.06f - 0.015f * Mathf.Cos(p * Mathf.Tau * 2));
        MoverPelvis(-up * bajada);
        RotarModelo(H("pelvis"), new Quaternion(Vector3.Up, 0.07f * Mathf.Cos(p * Mathf.Tau)));
        RotarModelo(H("spine_03"), new Quaternion(Vector3.Up, -0.1f * Mathf.Cos(p * Mathf.Tau)));
        RotarModelo(H("spine_01"), new Quaternion(Vector3.Right, 0.04f));
        const float apoyo = 0.6f;
        foreach (var (l, desfase) in new[] { ("l", 0f), ("r", 0.5f) })
        {
            var q = (p + desfase) % 1f;
            float z, alto, cabeceo;     // en unidades del esqueleto; z hacia adelante desde la cadera
            if (q < apoyo)
            {
                var u = q / apoyo;
                z = _zancada * apoyo * (0.5f - u);
                alto = 0;
                cabeceo = u < 0.2f ? Mathf.Lerp(0.22f, 0, u / 0.2f) : u > 0.75f ? -Mathf.Lerp(0, 0.55f, (u - 0.75f) / 0.25f) : 0;
            }
            else
            {
                var u = (q - apoyo) / (1 - apoyo);
                var s = u * u * (3 - 2 * u);
                z = _zancada * apoyo * (-0.5f + s);
                alto = _altoCadera * 0.11f * Mathf.Sin(Mathf.Pi * u);
                cabeceo = Mathf.Lerp(-0.55f, 0.22f, s);
            }
            // dirección del pie (tobillo → base de los dedos): la de reposo, girada por el cabeceo
            var dirReposo = _esq!.GetBoneGlobalRest(H("ball_" + l)).Origin - _esq.GetBoneGlobalRest(H("foot_" + l)).Origin;
            var dirPie = new Quaternion(lf, -cabeceo) * dirReposo.Normalized();
            var tobilloR = _esq.GetBoneGlobalRest(H("foot_" + l)).Origin;
            var bolaR = _esq.GetBoneGlobalRest(H("ball_" + l)).Origin;
            Vector3 objetivo;
            if (cabeceo >= 0)
                // apoyo de talón (o pie plano): manda el tobillo
                objetivo = tobilloR - up * tobilloR.Dot(up) + fw * z + up * (_piso + _altoTobillo + alto);
            else
            {
                // talón arriba: el pie gira sobre la base de los dedos, que queda quieta en el piso
                var bola = bolaR - up * bolaR.Dot(up) + fw * z + up * (_piso + _altoBola + (q < apoyo ? 0 : alto));
                objetivo = bola - dirPie * _largoPie;
            }
            IK2("thigh_" + l, "calf_" + l, "foot_" + l, objetivo, fw + up * 0.1f);
            if (Depurar && l == "l") GD.Print($"ik q={q:0.00} z={z:0.000} obj={objetivo} pie={P("foot_l")} err={(P("foot_l") - objetivo).Length():0.000} fw={fw} up={up}");
            ApuntarS("foot_" + l, "ball_" + l, dirPie);
            // dedos: planos en el piso mientras el talón se levanta
            ApuntarS("ball_" + l, "ball_leaf_" + l, cabeceo < 0 && q < apoyo ? (fw - up * 0.05f) : dirPie);
        }
        // brazos al revés que las piernas
        foreach (var (l, s, signo) in new[] { ("l", 1f, -1f), ("r", -1f, 1f) })
        {
            var a = signo * 0.32f * Mathf.Cos(p * Mathf.Tau);
            Apuntar("upperarm_" + l, "lowerarm_" + l, new Vector3(s * 0.14f, -1, Mathf.Tan(a)));
            Apuntar("lowerarm_" + l, "hand_" + l, new Vector3(s * 0.05f, -1, Mathf.Tan(a) + 0.35f + 0.12f * Mathf.Max(0, Mathf.Sin(a * 3))));
        }
        RotarModelo(H("Head"), new Quaternion(Vector3.Up, 0.05f * Mathf.Cos(p * Mathf.Tau)));
    }

    void PoseSentado(float t, float T)
    {
        Sentado = true;
        Posar();
        var w = Mathf.Tau / T;
        RotarModelo(H("spine_02"), new Quaternion(Vector3.Right, Mathf.Sin(w * t * 2) * 0.018f));
        RotarModelo(H("neck_01"), new Quaternion(Vector3.Up, Mathf.Sin(w * t) * 0.04f));
    }

    void PoseTeclear(float t, float T)
    {
        PoseSentado(t, T);
        var w = Mathf.Tau / T;
        RotarModelo(H("spine_02"), new Quaternion(Vector3.Right, 0.06f));
        RotarModelo(H("Head"), new Quaternion(Vector3.Right, 0.12f));
        // manos que tipean a destiempo; dedos subiendo y bajando
        RotarModelo(H("hand_r"), new Quaternion(Vector3.Right, Mathf.Sin(w * t * 9) * 0.07f));
        RotarModelo(H("hand_l"), new Quaternion(Vector3.Right, Mathf.Sin(w * t * 8 + 2) * 0.07f));
        RotarModelo(H("lowerarm_r"), new Quaternion(Vector3.Up, Mathf.Sin(w * t * 2) * 0.05f));
        RotarModelo(H("lowerarm_l"), new Quaternion(Vector3.Up, Mathf.Sin(w * t * 3 + 1) * 0.05f));
    }

    void PoseHablarSentado(float t, float T)
    {
        PoseSentado(t, T);
        var w = Mathf.Tau / T;
        RotarModelo(H("spine_03"), new Quaternion(Vector3.Up, Mathf.Sin(w * t) * 0.07f));
        RotarModelo(H("lowerarm_r"), new Quaternion(Vector3.Right, -0.35f + Mathf.Sin(w * t * 3) * 0.15f));
        RotarModelo(H("hand_r"), new Quaternion(Vector3.Forward, Mathf.Sin(w * t * 3) * 0.25f));
        RotarModelo(H("Head"), new Quaternion(Vector3.Right, Mathf.Sin(w * t * 5) * 0.03f));
    }

    // ---------- grabar clips y armar el AnimationTree ----------

    Animation Grabar(string nombre, float largo, float fps, Action<float, float> pose)
    {
        var anim = new Animation { Length = largo, LoopMode = Animation.LoopModeEnum.Linear };
        var ruta = _esq!.Name + ":";
        var pistas = new Dictionary<string, int>();
        foreach (var h in HuesosAnim)
        {
            if (H(h) < 0) continue;
            var tr = anim.AddTrack(Animation.TrackType.Rotation3D);
            anim.TrackSetPath(tr, ruta + h);
            anim.TrackSetInterpolationType(tr, Animation.InterpolationType.Linear);
            pistas[h] = tr;
        }
        var trPos = anim.AddTrack(Animation.TrackType.Position3D);
        anim.TrackSetPath(trPos, ruta + "pelvis");
        var cuadros = Mathf.Max(2, (int)Mathf.Round(largo * fps));
        for (var i = 0; i <= cuadros; i++)
        {
            var t = largo * i / cuadros;
            PoseDescanso();
            pose(i == cuadros ? 0 : t, largo);   // el último cuadro repite el primero: el bucle no salta
            foreach (var (h, tr) in pistas) anim.RotationTrackInsertKey(tr, t, _esq.GetBonePoseRotation(H(h)));
            anim.PositionTrackInsertKey(trPos, t, _esq.GetBonePosePosition(H("pelvis")));
        }
        return anim;
    }

    void ArmarAnimaciones(Node3D modelo)
    {
        if (_esq is null) return;
        _m = (_raiz.GlobalTransform.AffineInverse() * _esq.GlobalTransform).Basis.Orthonormalized();
        _escala = (_raiz.GlobalTransform.AffineInverse() * _esq.GlobalTransform).Basis.Scale.Y;
        var eraSentado = Sentado;
        MedirPiernas();
        var lib = new AnimationLibrary();
        lib.AddAnimation("de_pie", Grabar("de_pie", 4f, 15, PoseDePie));
        lib.AddAnimation("hablar_de_pie", Grabar("hablar_de_pie", 4f, 20, PoseHablarDePie));
        lib.AddAnimation("caminar", Grabar("caminar", PeriodoPaso, 30, PoseCaminar));
        lib.AddAnimation("sentado", Grabar("sentado", 4f, 15, PoseSentado));
        lib.AddAnimation("teclear", Grabar("teclear", 2f, 30, PoseTeclear));
        lib.AddAnimation("hablar_sentado", Grabar("hablar_sentado", 4f, 20, PoseHablarSentado));
        Sentado = eraSentado;

        _player = new AnimationPlayer { Name = "Animaciones" };
        var padre = _esq.GetParent();
        padre.AddChild(_player);
        _player.RootNode = _player.GetPathTo(padre);
        _player.AddAnimationLibrary("", lib);

        // máquina de estados: de pie (con mezcla de hablar), caminar (con velocidad), sentado (teclear/hablar)
        var sm = new AnimationNodeStateMachine();
        var dePie = new AnimationNodeBlendTree();
        dePie.AddNode("quieto", new AnimationNodeAnimation { Animation = "de_pie" });
        dePie.AddNode("habla", new AnimationNodeAnimation { Animation = "hablar_de_pie" });
        dePie.AddNode("mezcla", new AnimationNodeBlend2());
        dePie.ConnectNode("mezcla", 0, "quieto");
        dePie.ConnectNode("mezcla", 1, "habla");
        dePie.ConnectNode("output", 0, "mezcla");
        var caminar = new AnimationNodeBlendTree();
        caminar.AddNode("ciclo", new AnimationNodeAnimation { Animation = "caminar" });
        caminar.AddNode("vel", new AnimationNodeTimeScale());
        caminar.ConnectNode("vel", 0, "ciclo");
        caminar.ConnectNode("output", 0, "vel");
        var sentado = new AnimationNodeBlendTree();
        sentado.AddNode("quieto", new AnimationNodeAnimation { Animation = "sentado" });
        sentado.AddNode("teclea", new AnimationNodeAnimation { Animation = "teclear" });
        sentado.AddNode("habla", new AnimationNodeAnimation { Animation = "hablar_sentado" });
        sentado.AddNode("trabajo", new AnimationNodeBlend2());
        sentado.AddNode("mezcla", new AnimationNodeBlend2());
        sentado.ConnectNode("trabajo", 0, "quieto");
        sentado.ConnectNode("trabajo", 1, "teclea");
        sentado.ConnectNode("mezcla", 0, "trabajo");
        sentado.ConnectNode("mezcla", 1, "habla");
        sentado.ConnectNode("output", 0, "mezcla");
        sm.AddNode("de_pie", dePie, new Vector2(0, 0));
        sm.AddNode("caminar", caminar, new Vector2(200, 0));
        sm.AddNode("sentado", sentado, new Vector2(0, 200));
        AnimationNodeStateMachineTransition Tr(float xf) => new() { XfadeTime = xf, SwitchMode = AnimationNodeStateMachineTransition.SwitchModeEnum.Immediate };
        sm.AddTransition("Start", Sentado ? "sentado" : "de_pie", new AnimationNodeStateMachineTransition());
        sm.AddTransition("de_pie", "caminar", Tr(0.25f));
        sm.AddTransition("caminar", "de_pie", Tr(0.3f));
        sm.AddTransition("de_pie", "sentado", Tr(0.6f));
        sm.AddTransition("sentado", "de_pie", Tr(0.6f));

        _arbol = new AnimationTree { Name = "Arbol", TreeRoot = sm, AnimPlayer = _player.GetPath(), Active = true };
        padre.AddChild(_arbol);
        _arbol.AnimPlayer = _arbol.GetPathTo(_player);
        _arbol.Set("parameters/sentado/trabajo/blend_amount", 1.0f);
        _playback = (AnimationNodeStateMachinePlayback)_arbol.Get("parameters/playback");
        _playback.Start(Sentado ? "sentado" : "de_pie");

        // primer cuadro de la pose, para medir la cadera sentada
        PoseDescanso();
        if (Sentado) PoseSentado(0, 4); else PoseDePie(0, 4);

        // la mirada se aplica DESPUÉS de la animación, como modificador del esqueleto
        var mirada = new MiradaModifier { Persona = this };
        _esq.AddChild(mirada);
    }

    /// <summary>Elige el estado de la animación según lo que está haciendo la persona.</summary>
    void ActualizarAnimacion(float dt)
    {
        if (_arbol is null || _playback is null) return;
        _hablarMezcla = Mathf.MoveToward(_hablarMezcla, Hablando ? 1 : 0, dt * 3f);
        string meta = Sentado ? "sentado" : Velocidad > 0.05f ? "caminar" : "de_pie";
        if (_playback.GetCurrentNode() != meta) _playback.Travel(meta);
        _arbol.Set("parameters/de_pie/mezcla/blend_amount", _hablarMezcla);
        _arbol.Set("parameters/sentado/mezcla/blend_amount", _hablarMezcla);
        _arbol.Set("parameters/caminar/vel/scale", Mathf.Max(0.2f, Velocidad / VelocidadPaso));
    }

    /// <summary>Nombre del estado de animación actual (para pruebas).</summary>
    public string EstadoAnimacion => _playback?.GetCurrentNode().ToString() ?? "";

    /// <summary>Mueve la cabeza y el cuello hacia el jugador encima de cualquier animación.</summary>
    public partial class MiradaModifier : SkeletonModifier3D
    {
        public Persona? Persona;
        public override void _ProcessModificationWithDelta(double delta) => Persona?.AplicarMirada((float)delta);
    }
}
