using UnityEngine;

/// <summary>
/// Pose / external control bridge. Browser JS or other input can set these for one frame.
/// </summary>
public static class PoseInput
{
    private static bool left, right, up, down;

    public static void Left() => left = true;
    public static void Right() => right = true;
    public static void Up() => up = true;
    public static void Down() => down = true;

    public static bool ConsumeLeft() { var v = left; left = false; return v; }
    public static bool ConsumeRight() { var v = right; right = false; return v; }
    public static bool ConsumeUp() { var v = up; up = false; return v; }
    public static bool ConsumeDown() { var v = down; down = false; return v; }
}

public class PoseInputReceiver : MonoBehaviour
{
    public void PoseLeft() => PoseInput.Left();
    public void PoseRight() => PoseInput.Right();
    public void PoseUp() => PoseInput.Up();
    public void PoseDown() => PoseInput.Down();
}
