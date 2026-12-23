using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace CatEarScratches;

// Entry point: BepInEx creates this class when the game starts and calls Load().
[BepInPlugin("mdrg.catearscratches", "Cat Ear Scratches", "1.0.2")]
public class Plugin : BasePlugin
{
    internal static ManualLogSource Logger;

    internal static ConfigEntry<float> PurrVolume, PurrDelay;
    internal static ConfigEntry<float> SmileDelay, Blush, EarTwitch;
    internal static ConfigEntry<float> HandPose, HandRangeOut, HandRangeIn, HandRangeUpDown, HandSmoothing, HandSlide, HandEnterFrom, HandExitTo;
    internal static ConfigEntry<float> HeadTurn, HeadUp, HeadTilt, HeadCircle, HeadSpeed;
    internal static ConfigEntry<float> EyesClosedMin, EyesClosedMax, EyesOpenMin, EyesOpenMax;

    public override void Load()
    {
        Logger = Log;

        PurrVolume = Setting("Purr", "Volume", 0.04f, 0f, 1f, "Purr volume. The game's sound effects volume applies on top of it.");
        PurrDelay = Setting("Purr", "DelaySeconds", 3f, 0f, 10f, "Seconds of scratching before she purrs, rubs her head against the hand and closes her eyes.");

        SmileDelay = Setting("Face", "SmileDelay", 1.5f, 0f, 10f, "Seconds of scratching before she starts to smile.");
        Blush = Setting("Face", "Blush", 0.7f, 0f, 1f, "Blush while purring.");
        EarTwitch = Setting("Face", "EarTwitch", 0.4f, 0f, 1f, "How much the ears twitch.");

        HandPose = Setting("Hand", "Pose", 0.45f, 0f, 1f, "Where the hand rests: 0 is the top of the head, 1 is the far side of the ear.");
        HandRangeOut = Setting("Hand", "RangeOut", 0.5f, 0.01f, 1f, "How far the mouse can move the hand away from the face.");
        HandRangeIn = Setting("Hand", "RangeIn", 0.1f, 0.01f, 1f, "How far the mouse can move the hand toward the face.");
        HandRangeUpDown = Setting("Hand", "RangeUpDown", 0.15f, 0.01f, 1f, "How far the mouse can move the hand up or down.");
        HandSmoothing = Setting("Hand", "Smoothing", 0.12f, 0.01f, 1f, "Seconds the hand takes to catch up with the mouse.");
        HandSlide = Setting("Hand", "SlideSeconds", 0.25f, 0.02f, 1f, "Seconds the hand takes to appear on an ear or to leave it.");
        HandEnterFrom = Setting("Hand", "EnterFrom", 0.15f, 0f, 1f, "How far outside the hand starts when it slides onto an ear.");
        HandExitTo = Setting("Hand", "ExitTo", 0.25f, 0f, 1f, "How far outside the hand goes when it leaves an ear.");

        HeadTurn = Setting("Head", "Turn", 0.3f, 0f, 1f, "How far the head turns toward the hand.");
        HeadUp = Setting("Head", "Up", 0.85f, 0f, 1f, "How far the head lifts into the hand.");
        HeadTilt = Setting("Head", "Tilt", -0.23f, -1f, 1f, "How far the head tilts. Below 0 pushes the ear into the palm.");
        HeadCircle = Setting("Head", "CircleSize", 0.3f, 0f, 1f, "Size of the circle she rubs her head along.");
        HeadSpeed = Setting("Head", "CirclesPerSecond", 0.5f, 0f, 3f, "How fast she rubs her head.");

        EyesClosedMin = Setting("Eyes", "ClosedMin", 1f, 0.1f, 10f, "Shortest time her eyes stay closed, in seconds.");
        EyesClosedMax = Setting("Eyes", "ClosedMax", 2.5f, 0.1f, 10f, "Longest time her eyes stay closed, in seconds.");
        EyesOpenMin = Setting("Eyes", "OpenMin", 1.5f, 0.1f, 10f, "Shortest time her eyes stay open, in seconds.");
        EyesOpenMax = Setting("Eyes", "OpenMax", 4f, 0.1f, 10f, "Longest time her eyes stay open, in seconds.");

        Harmony.CreateAndPatchAll(typeof(Hooks));
    }

    private ConfigEntry<float> Setting(string section, string key, float value, float min, float max, string text) =>
        Config.Bind(section, key, value, new ConfigDescription(text, new AcceptableValueRange<float>(min, max)));
}
