using UnityEngine;

/// <summary>
/// Pose / external control bridge. Browser JS or other input can set these for one frame.
/// </summary>
public static class PoseInput
{
    private static int leftCount, rightCount, upCount, downCount;

    public static void Left() => leftCount++;
    public static void Right() => rightCount++;
    public static void Up() => upCount++;
    public static void Down() => downCount++;

    public static bool ConsumeLeft() { if (leftCount <= 0) return false; leftCount--; return true; }
    public static bool ConsumeRight() { if (rightCount <= 0) return false; rightCount--; return true; }
    public static bool ConsumeUp() { if (upCount <= 0) return false; upCount--; return true; }
    public static bool ConsumeDown() { if (downCount <= 0) return false; downCount--; return true; }
}

public class PoseInputReceiver : MonoBehaviour
{
    public void PoseLeft() => PoseInput.Left();
    public void PoseRight() => PoseInput.Right();
    public void PoseUp() => PoseInput.Up();
    public void PoseDown() => PoseInput.Down();
}
