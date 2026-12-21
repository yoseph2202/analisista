using Godot;

namespace Analisista.Game;

/// <summary>
/// Jugador en primera persona: CharacterBody3D con cápsula, aceleración y frenado suaves,
/// correr (Shift), agacharse (C), mirar con el ratón y usar con E.
/// La física va a 60 pasos por segundo con interpolación; la cámara se actualiza cada cuadro
/// para que mirar con el ratón no tenga retraso.
/// </summary>
public partial class Jugador : CharacterBody3D
{
    [Export] public float VelCaminar = 2.6f;
    [Export] public float VelCorrer = 4.2f;
    [Export] public float VelAgachado = 1.2f;
    [Export] public float Aceleracion = 5f;
    [Export] public float Frenado = 7f;
    [Export] public float AlturaOjos = 1.62f;
    [Export] public float AlturaAgachado = 0.95f;

    [Signal] public delegate void UsarEventHandler(string clave);
    [Signal] public delegate void PasoEventHandler();
    [Signal] public delegate void ApuntaCambioEventHandler(string clave);

    public Camera3D Camara { get; private set; } = null!;
    RayCast3D _mira = null!;
    CollisionShape3D _colision = null!;

    public float Giro;       // izquierda/derecha (radianes)
    public float Cabeceo;    // arriba/abajo
    public bool Agachado;
    /// <summary>Si es false, el jugador no se mueve (diálogo, computadora, pausa).</summary>
    public bool Activo = true;
    public string Apuntado { get; private set; } = "";
    public float Temblor;    // sacudida de cámara (sismo, Fase 4)

    float _alto;
    float _paso;
    bool _moviendo;

    public override void _Ready()
    {
        Camara = GetNode<Camera3D>("Camara");
        _mira = GetNode<RayCast3D>("Camara/Mira");
        _colision = GetNode<CollisionShape3D>("Colision");
        _alto = AlturaOjos;
        _mira.AddException(this);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!Activo) return;
        if (e is InputEventMouseMotion m && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            var g = Juego.I.Graficos;
            var s = 0.0022f * g.Sensibilidad;
            Giro -= m.ScreenRelative.X * s;
            Cabeceo -= m.ScreenRelative.Y * s * (g.InvertirY ? -1 : 1);
            Cabeceo = Mathf.Clamp(Cabeceo, -1.35f, 1.35f);
        }
        if (e.IsActionPressed(Entradas.Agacharse)) Agachado = !Agachado;
        if (e.IsActionPressed(Entradas.Usar) && Apuntado != "")
        {
            GetViewport().SetInputAsHandled();
            EmitSignal(SignalName.Usar, Apuntado);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        var dt = (float)delta;
        var entrada = Activo ? Input.GetVector(Entradas.Izquierda, Entradas.Derecha, Entradas.Adelante, Entradas.Atras) : Vector2.Zero;
        if (Activo)
        {
            if (Input.IsActionPressed(Entradas.GirarIzq)) Giro += dt * 2.2f;
            if (Input.IsActionPressed(Entradas.GirarDer)) Giro -= dt * 2.2f;
        }
        var corre = Input.IsActionPressed(Entradas.Correr) && !Agachado;
        var vel = Agachado ? VelAgachado : (corre ? VelCorrer : VelCaminar) * (1f + (float)Juego.I.ValorHab("paso_ligero"));
        var dir = new Basis(Vector3.Up, Giro) * new Vector3(entrada.X, 0, entrada.Y);
        var meta = dir * vel;
        var v = Velocity;
        var horiz = new Vector3(v.X, 0, v.Z);
        horiz = horiz.MoveToward(meta, (meta.LengthSquared() > 0.01f ? Aceleracion : Frenado) * vel * dt);
        v.X = horiz.X;
        v.Z = horiz.Z;
        v.Y = IsOnFloor() ? 0 : v.Y - 9.8f * dt;
        Velocity = v;
        MoveAndSlide();
        _moviendo = horiz.Length() > 0.3f;
        if (_moviendo)
        {
            var antes = Mathf.FloorToInt(_paso / Mathf.Pi);
            _paso += dt * horiz.Length() * 3.1f;
            if (Mathf.FloorToInt(_paso / Mathf.Pi) != antes && IsOnFloor()) EmitSignal(SignalName.Paso);
        }

        // agacharse: la cápsula se achica para no atravesar nada
        var cap = (CapsuleShape3D)_colision.Shape;
        var altoCap = Agachado ? 1.1f : 1.7f;
        cap.Height = Mathf.MoveToward(cap.Height, altoCap, dt * 4);
        _colision.Position = new Vector3(0, cap.Height / 2, 0);

        // ¿qué estoy mirando?
        var nuevo = "";
        if (Activo && _mira.IsColliding() && _mira.GetCollider() is Node n && n.HasMeta("clave"))
            nuevo = (string)n.GetMeta("clave");
        if (nuevo != Apuntado)
        {
            Apuntado = nuevo;
            EmitSignal(SignalName.ApuntaCambio, Apuntado);
        }
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        var g = Juego.I.Graficos;
        _alto = Mathf.Lerp(_alto, Agachado ? AlturaAgachado : AlturaOjos, Mathf.Min(1, dt * 10));
        var bob = g.Balanceo && !g.MenosMovimiento && _moviendo && IsOnFloor() ? Mathf.Sin(_paso) * 0.025f : 0f;
        var pos = GetGlobalTransformInterpolated().Origin + new Vector3(0, _alto + bob, 0);
        var t = g.MenosMovimiento ? Temblor * 0.3f : Temblor;
        if (t > 0)
        {
            var r = new RandomNumberGenerator();
            pos += new Vector3(r.RandfRange(-0.5f, 0.5f) * t * 0.09f, r.RandfRange(-0.5f, 0.5f) * t * 0.05f, 0);
        }
        if (!_enTransicion)
        {
            Camara.GlobalTransform = new Transform3D(Basis.FromEuler(new Vector3(Cabeceo, Giro, 0)), pos);
            Camara.Fov = g.Fov;
        }
    }

    // ---------- transiciones de cámara (sentarse en la computadora, ir directo) ----------

    bool _enTransicion;

    /// <summary>Mueve la cámara suavemente hasta un punto (por ejemplo, frente al monitor).</summary>
    public async void IrConCamara(Vector3 destino, Vector3 mirar, float segundos, System.Action? alTerminar = null)
    {
        _enTransicion = true;
        var desde = Camara.GlobalTransform;
        var hasta = new Transform3D(Basis.LookingAt(mirar - destino, Vector3.Up), destino);
        var tw = CreateTween().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tw.TweenMethod(Callable.From<float>(k => Camara.GlobalTransform = desde.InterpolateWith(hasta, k)), 0f, 1f, Juego.I.Graficos.MenosMovimiento ? 0.05f : segundos);
        await ToSignal(tw, Tween.SignalName.Finished);
        alTerminar?.Invoke();
    }

    public void SoltarCamara() => _enTransicion = false;

    /// <summary>"Ir directo": aparece en el punto y mira hacia el objetivo.</summary>
    public void Teletransportar(Vector3 pos, Vector2 mira, float cabeceo = -0.05f)
    {
        GlobalPosition = pos;
        Velocity = Vector3.Zero;
        Agachado = false;
        Giro = Mathf.Atan2(-(mira.X - pos.X), -(mira.Y - pos.Z));
        Cabeceo = cabeceo;
        ResetPhysicsInterpolation();
    }
}
