using Godot;

namespace Analisista.Game;

/// <summary>Teclas del juego. Se registran en código para que sean fáciles de leer y cambiar.</summary>
public static class Entradas
{
    public const string Adelante = "mover_adelante", Atras = "mover_atras", Izquierda = "mover_izquierda", Derecha = "mover_derecha";
    public const string GirarIzq = "girar_izquierda", GirarDer = "girar_derecha";
    public const string Correr = "correr", Agacharse = "agacharse", Usar = "usar", Pausa = "pausa", Avanzar = "avanzar_dialogo";

    public static void Registrar()
    {
        Tecla(Adelante, Key.W, Key.Up);
        Tecla(Atras, Key.S, Key.Down);
        Tecla(Izquierda, Key.A);
        Tecla(Derecha, Key.D);
        Tecla(GirarIzq, Key.Left);
        Tecla(GirarDer, Key.Right);
        Tecla(Correr, Key.Shift);
        Tecla(Agacharse, Key.C, Key.Ctrl);
        Tecla(Usar, Key.E);
        Tecla(Pausa, Key.Escape);
        Tecla(Avanzar, Key.Enter, Key.Space, Key.E, Key.KpEnter);
        // Mando (opcional): stick izquierdo para caminar, A para usar, Start para pausa
        Eje(Adelante, JoyAxis.LeftY, -1); Eje(Atras, JoyAxis.LeftY, 1); Eje(Izquierda, JoyAxis.LeftX, -1); Eje(Derecha, JoyAxis.LeftX, 1);
        Boton(Usar, JoyButton.A); Boton(Avanzar, JoyButton.A); Boton(Pausa, JoyButton.Start); Boton(Agacharse, JoyButton.B);
    }

    static void Asegurar(string accion)
    {
        if (!InputMap.HasAction(accion)) InputMap.AddAction(accion, 0.25f);
    }

    static void Tecla(string accion, params Key[] teclas)
    {
        Asegurar(accion);
        foreach (var k in teclas) InputMap.ActionAddEvent(accion, new InputEventKey { PhysicalKeycode = k });
    }

    static void Eje(string accion, JoyAxis eje, float signo)
    {
        Asegurar(accion);
        InputMap.ActionAddEvent(accion, new InputEventJoypadMotion { Axis = eje, AxisValue = signo });
    }

    static void Boton(string accion, JoyButton b)
    {
        Asegurar(accion);
        InputMap.ActionAddEvent(accion, new InputEventJoypadButton { ButtonIndex = b });
    }
}
