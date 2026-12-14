using UnityEngine;
using UnityEngine.InputSystem;

internal readonly struct ContestantInput
{
    public readonly Key Up, Left, Down, Right, Action, Attack, Push, Run;
    public Key FinalAttack => Up==Key.W ? Key.E : Key.Period;
    public Key FinalPush => Up==Key.W ? Key.Q : Key.Comma;
    public Key FinalDodge => Up==Key.W ? Key.LeftCtrl : Key.RightCtrl;

    public ContestantInput(bool first)
    {
        Up=first?Key.W:Key.UpArrow;
        Left=first?Key.A:Key.LeftArrow;
        Down=first?Key.S:Key.DownArrow;
        Right=first?Key.D:Key.RightArrow;
        Action=first?Key.Space:Key.Enter;
        Attack=first?Key.F:Key.Period;
        Push=first?Key.G:Key.Comma;
        Run=first?Key.LeftShift:Key.RightShift;
    }

    public Vector2 Direction(Keyboard keys) => Vector2.ClampMagnitude(new Vector2(
        (keys[Right].isPressed?1:0)-(keys[Left].isPressed?1:0),
        (keys[Up].isPressed?1:0)-(keys[Down].isPressed?1:0)),1);
}
