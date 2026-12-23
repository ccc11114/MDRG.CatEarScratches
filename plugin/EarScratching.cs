using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Live2D.Cubism.Core;
using Live2D.Cubism.Framework.Physics;
using Live2D.Cubism.Framework.Raycasting;
using Live2D.Cubism.Rendering;
using UnityEngine;
using UnityEngine.Localization.Settings;
using Headpat = Live2DInteractableLimbUsage<Live2DInteractionController>;
using Point = System.Numerics.Vector2;

namespace CatEarScratches;

// The whole mod for one open scene: clickable ears, the hand, her head, face and purring.
//
// The hand is the game's own head pat hand. ParamHeadpat shows it, ParamHeadpatX and Y move it.
// For her right ear we use the same pose as for the left one and draw it mirrored.
//
// Sides everywhere: 1 is her left ear (right on the screen), -1 is her right ear, 0 is none.
internal sealed class EarScratching
{
    private readonly Live2DInteractionController _bot;
    private readonly Headpat _headpat;
    private readonly bool _cuddling;
    private readonly CubismRenderController _render;
    private readonly CubismPhysicsController _physics;
    private readonly Live2DInteractable _leftEar;
    private readonly Live2DInteractable _rightEar;      // null while cuddling

    private readonly Shape[] _hand;
    private readonly Shape _leftFront, _rightFront;
    private readonly EarPair[] _ears;
    private readonly Dictionary<IntPtr, Shape> _shapes = new();     // all of the above by renderer

    private Point[] _leftZone, _rightZone;      // where the ears can be clicked; they do not move when an ear bends
    private float _mirrorX;                     // the middle between the ears

    private int _hover;             // the ear under the mouse
    private int _held;              // the ear being scratched
    private bool _headHover;        // the mouse is over the game's head pat zone
    private float _heldTime;
    private Point _mouse;           // how far the mouse has dragged the hand
    private float _mousePath;       // mouse movement since the last frame
    private float _activity;        // 0 to 1: how lively the player scratches

    private int _handOn;            // the ear the hand is on; 0 means it belongs to the game's head pat
    private float _handShown;       // 0 to 1
    private bool _handHidden;       // we keep the hand hidden until it can change places
    private Point _handPos, _handSpeed;
    private float _exitX;
    private int _settleFrames;
    private float _hairX, _hairSpeed, _realX;

    private readonly ParamDriver _leftEarTwitch, _rightEarTwitch, _blush, _eyesOpen, _eyesHappy, _headX, _headY, _headZ;
    private float _twitch;
    private int _twitchSide;
    private float _lean;            // 0 to 1: how much the head follows us instead of the game
    private int _leanSide;
    private float _circle;
    private Vector3 _headPose, _headSpeed;
    private bool _eyesClosed;
    private float _eyesTimer, _eyesShut;

    public EarScratching(Live2DInteractionController bot, Headpat headpat, bool cuddling)
    {
        _bot = bot;
        _headpat = headpat;
        _cuddling = cuddling;
        _render = bot.Model.GetComponent<CubismRenderController>();
        _physics = bot.Model.GetComponent<CubismPhysicsController>();

        _hand = new[] { Find("headpet_1"), Find("headpet_2"), Find("headpet_3") };
        _leftFront = Find("CatearFrontL");
        _rightFront = Find("CatearFrontR");
        _ears = new[]
        {
            new EarPair(_leftFront, _rightFront),
            new EarPair(Find("CatearMidL"), Find("CatearMidR")),
            new EarPair(Find("CatearBackL"), Find("CatearBackR")),
        };

        _leftEarTwitch = new ParamDriver(bot.ParamEarL);
        _rightEarTwitch = new ParamDriver(bot.ParamEarR);
        _blush = new ParamDriver(bot.ParamBlush);
        _eyesOpen = new ParamDriver(bot.ParamEyeOpen);
        _eyesHappy = new ParamDriver(bot.ParamEyesHappy);
        _headX = new ParamDriver(bot.ParamHeadX);
        _headY = new ParamDriver(bot.ParamHeadY);
        _headZ = new ParamDriver(bot.ParamHeadZ);

        _leftEar = AddEar(1, bot.Part_CatearFrontL);

        // In bed this ear is behind the pillow, but the hand is drawn in front of it.
        if (!cuddling) _rightEar = AddEar(-1, bot.Part_CatearFrontR);
    }

    public bool Uses(Live2DController controller) => controller.Pointer == _bot.Pointer;

    public void Stop()
    {
        _bot.RemoveInteractable(_leftEar.Cast<ILive2DInteractableHoverable>());
        if (_rightEar != null) _bot.RemoveInteractable(_rightEar.Cast<ILive2DInteractableHoverable>());
        if (_handOn != 0 || _handHidden)
        {
            MoveHandTo(0);
            Put(_bot.ParamHeadpat, _bot.ParamHeadpat.MinimumValue);
        }
        foreach (var shape in _hand)
        {
            shape.Restore();
            shape.EndFade();
        }
        foreach (var ear in _ears) ear.Restore();
        foreach (var driver in new[] { _leftEarTwitch, _rightEarTwitch, _blush, _eyesOpen, _eyesHappy, _headX, _headY, _headZ }) driver.Release();
        Purr.Stop();
    }

    private Shape Find(string name)
    {
        var shape = new Shape(_bot.GetCachedPart(name));
        _shapes[shape.Id] = shape;
        return shape;
    }

    // ---------------------------------------------------------------- mouse

    // Makes an ear clickable. Everything is passed on to the game's head pat, so her mood and reactions stay the game's own.
    private Live2DInteractable AddEar(int side, Live2DController.Live2DControllerPart part)
    {
        var locale = LocalizationSettings.SelectedLocale;
        bool russian = locale != null && locale.Identifier.Code.StartsWith("ru");

        var ear = new Live2DInteractable
        {
            HoverCursor = _headpat.HoverCursor,
            InfoSls = SimpleLocalizedString.CreateInstanceReplacement(russian ? "Почесать ушко" : "Scratch the ear"),
            ActiveFunc = (Func<bool>)EarsVisible,
            OnHoverStart = (Action)(() =>
            {
                _hover = side;
                _headpat.StartHover();
            }),
            OnHoverEnd = (Action)(() =>
            {
                _hover = 0;
                _headpat.EndHover();
            }),
            OnHoldStart = (Action<CubismDrawable>)(drawable =>
            {
                _held = side;
                _mouse = Point.Zero;
                _headpat.StartHold(drawable);
            }),
            OnHeld = (Action<Vector2>)(move =>
            {
                Drag(move);
                _headpat.ContinueHold(move);
            }),
            OnHeldFixed = (Action)(() => _headpat.ContinueHoldFixed()),
            OnHoldEnd = (Action)(() =>
            {
                _held = 0;
                _heldTime = 0f;
                _headpat.EndHold();
            }),
        };

        var parts = new Il2CppSystem.Collections.Generic.List<Live2DController.Live2DControllerPart>();
        parts.Add(part);
        _bot.AddInteractable(parts.Cast<Il2CppSystem.Collections.Generic.IEnumerable<Live2DController.Live2DControllerPart>>(), ear, CubismRaycastablePrecision.BoundingBox, 0);
        return ear;
    }

    private void Drag(Vector2 move)
    {
        // Past its limits the hand stops, but the mouse can go on a little, up to 3 ranges.
        float limitX = 3f * Mathf.Max(Plugin.HandRangeOut.Value, Plugin.HandRangeIn.Value);
        float limitY = 3f * Plugin.HandRangeUpDown.Value;
        _mouse.X = Mathf.Clamp(_mouse.X + move.x * 32f, -limitX, limitX);
        _mouse.Y = Mathf.Clamp(_mouse.Y + move.y * 24f, -limitY, limitY);
        _mousePath += move.magnitude;
    }

    private bool EarsVisible() =>
        IsVisible(_bot.Part_CatearFrontL) || IsVisible(_bot.Part_CatearFrontR) || IsVisible(_bot.Part_CatearMidL) || IsVisible(_bot.Part_CatearMidR);

    private static bool IsVisible(Live2DController.Live2DControllerPart part) =>
        part.GameObject.activeInHierarchy && part.MeshRenderer.enabled && part.CubismRenderer.Opacity > 0.01f;

    public void BeforeRaycast(CubismModel model)
    {
        if (model.Pointer != _bot.Model.Pointer || _leftZone == null) return;
        var head = ReadHead();
        if (!head.Valid) return;
        _leftFront.SetClickZone(head, _leftZone);
        _rightFront.SetClickZone(head, _rightZone);
    }

    // The head pat zone overlaps the ears. An ear wins, and the zone keeps only its lower half.
    // Only remove hits here: changing or adding them crashes the game.
    public void AfterRaycast(CubismModel model, Il2CppSystem.Collections.Generic.List<CubismRaycastHit> hits)
    {
        if (model.Pointer != _bot.Model.Pointer) return;
        _headHover = false;
        if (hits == null || !EarsVisible()) return;

        bool onEar = false;
        for (int i = 0; i < hits.Count; i++)
            onEar |= Hit(hits[i], _bot.Part_CatearFrontL) || (_rightEar != null && Hit(hits[i], _bot.Part_CatearFrontR));

        float middle = _bot.HitAreaHeadpat.MeshRenderer.bounds.center.y;
        for (int i = hits.Count - 1; i >= 0; i--)
        {
            if (!Hit(hits[i], _bot.HitAreaHeadpat)) continue;
            if (onEar || hits[i].WorldPosition.y > middle) hits.RemoveAt(i);
            else _headHover = true;
        }
    }

    private static bool Hit(CubismRaycastHit hit, Live2DController.Live2DControllerPart part) => hit.Drawable.gameObject.Pointer == part.GameObject.Pointer;

    // ---------------------------------------------------------------- every frame

    public void Step(Live2DController controller)
    {
        float dt = Time.deltaTime;
        if (!Uses(controller) || dt <= 0f) return;

        if (_held != 0) _heldTime += dt;
        else _mouse *= Mathf.Pow(0.75f, dt * 60f);

        float speed = Mathf.Clamp01(_mousePath / dt * 53f);
        _mousePath = 0f;
        _activity = Mathf.Lerp(_activity, _held != 0 ? speed : 0f, 1f - Mathf.Exp(-dt * 2.5f));

        StepHand(dt);
        bool enjoys = _held != 0 && _held == _handOn && _heldTime >= Plugin.PurrDelay.Value;
        Purr.Step(enjoys, dt);
        StepHead(enjoys, dt);
        StepEyes(enjoys, dt);
        StepFace(dt);
    }

    private void StepHand(float dt)
    {
        if (_settleFrames > 0) _settleFrames--;

        // The hand jumps between the head and the ears only while nobody can see it.
        int wanted = WantedPlace();
        bool unseen = _handOn == 0 ? _bot.ParamHeadpat.GetRealValue() <= -0.98f : _handShown <= 0.01f;
        if (wanted != _handOn && unseen) MoveHandTo(wanted);

        bool leaving = wanted != _handOn;
        if (leaving || _handHidden) ShowHand(!leaving && (_hover != 0 || _held != 0 || _headHover));
        _handHidden = leaving;
        if (_handOn == 0) return;

        bool active = !leaving && (_held != 0 || _hover != 0);
        _handShown = Mathf.MoveTowards(_handShown, active ? 1f : 0f, dt / Plugin.HandSlide.Value);

        var target = new Point(_exitX, _handPos.Y);
        if (active)
        {
            float outward = _mouse.X * _handOn;
            target.X = Plugin.HandPose.Value + SoftLimit(outward, outward > 0f ? Plugin.HandRangeOut.Value : Plugin.HandRangeIn.Value);
            target.Y = SoftLimit(_mouse.Y, Plugin.HandRangeUpDown.Value);
        }
        _handPos.X = Mathf.SmoothDamp(_handPos.X, target.X, ref _handSpeed.X, Plugin.HandSmoothing.Value, Mathf.Infinity, dt);
        _handPos.Y = Mathf.SmoothDamp(_handPos.Y, target.Y, ref _handSpeed.Y, Plugin.HandSmoothing.Value, Mathf.Infinity, dt);
        if (active) _exitX = _handPos.X + Plugin.HandExitTo.Value;

        Put(_bot.ParamHeadpatX, _handPos.X);
        Put(_bot.ParamHeadpatY, _handPos.Y);
    }

    private int WantedPlace()
    {
        if (_leftZone == null) return 0;        // the ears are not measured yet
        if (_held != 0) return _held;
        if (_bot.IsHeld(_headpat.Cast<ILive2DInteractable>())) return 0;
        if (_hover != 0) return _hover;
        return _headHover || _handShown <= 0.01f ? 0 : _handOn;     // over nothing: first slide away from the ear
    }

    private void MoveHandTo(int place)
    {
        _handOn = place;
        _handShown = 0f;
        _handSpeed = Point.Zero;
        _mouse = Point.Zero;
        if (place != 0)
        {
            _handPos = new Point(Plugin.HandPose.Value + Plugin.HandEnterFrom.Value, 0f);
            _exitX = _handPos.X;
            return;
        }
        _handPos = Point.Zero;
        _settleFrames = 2;
        Put(_bot.ParamHeadpatX, 0f);
        Put(_bot.ParamHeadpatY, 0f);
    }

    private void ShowHand(bool show) => _bot.ParamHeadpat.Value = show ? _bot.ParamHeadpat.MaximumValue : _bot.ParamHeadpat.MinimumValue;

    // Sets a parameter at once, without the game's smoothing.
    private static void Put(Live2DParameter param, float value)
    {
        value = Mathf.Clamp(value, param.MinimumValue, param.MaximumValue);
        param.Value = value;
        param.SetOnlyRealValue(value);
    }

    // Follows the value near 0 and slows down smoothly toward the limit.
    private static float SoftLimit(float value, float limit) => limit * MathF.Tanh(value / limit);

    // The head leans into the hand and rubs against it along a circle.
    private void StepHead(bool enjoys, float dt)
    {
        if (enjoys) _leanSide = _held;
        _lean = Mathf.MoveTowards(_lean, enjoys ? 1f : 0f, dt / 0.5f);
        if (_lean <= 0f)
        {
            _headX.Release();
            _headY.Release();
            _headZ.Release();
            _headPose = _headSpeed = Vector3.zero;
            return;
        }

        // In bed she turns, tilts and circles the other way, half as far and half as fast.
        float scale = _cuddling ? -0.5f : 1f;
        _circle += scale * dt * Mathf.PI * 2f * Plugin.HeadSpeed.Value;
        float size = Mathf.Abs(scale) * Plugin.HeadCircle.Value * (0.4f + 0.6f * _activity);
        float sideways = -Mathf.Cos(_circle) * size, upDown = Mathf.Sin(_circle) * size;
        var target = new Vector3(
            _leanSide * (scale * Plugin.HeadTurn.Value + sideways),
            Plugin.HeadUp.Value + upDown,
            -_leanSide * (scale * Plugin.HeadTilt.Value + sideways));
        _headPose = Vector3.SmoothDamp(_headPose, target, ref _headSpeed, 0.15f, Mathf.Infinity, dt);

        float w = Mathf.SmoothStep(0f, 1f, _lean);
        _headX.Ease(Mathf.Lerp(_headX.Game, _headPose.x * _headX.Max, w));
        _headY.Ease(Mathf.Lerp(_headY.Game, _headPose.y * _headY.Max, w));
        _headZ.Ease(Mathf.Lerp(_headZ.Game, _headPose.z * _headZ.Max, w));
    }

    // Now and then she closes her eyes for a random time.
    private void StepEyes(bool enjoys, float dt)
    {
        _eyesTimer -= dt;
        if (!enjoys)
        {
            _eyesClosed = false;
            _eyesTimer = 0f;
        }
        else if (_eyesTimer <= 0f)
        {
            _eyesClosed = !_eyesClosed;
            _eyesTimer = _eyesClosed
                ? RandomBetween(Plugin.EyesClosedMin.Value, Plugin.EyesClosedMax.Value)
                : RandomBetween(Plugin.EyesOpenMin.Value, Plugin.EyesOpenMax.Value);
        }

        _eyesShut = Mathf.MoveTowards(_eyesShut, _eyesClosed ? 1f : 0f, dt / 0.15f);
        if (_eyesShut <= 0f)
        {
            _eyesOpen.Release();
            _eyesHappy.Release();
            return;
        }
        float w = Mathf.SmoothStep(0f, 1f, _eyesShut);
        _eyesOpen.Snap(Mathf.Lerp(_eyesOpen.Game, _eyesOpen.Min, w));
        _eyesHappy.Snap(Mathf.Lerp(_eyesHappy.Game, _eyesHappy.Max, w));
    }

    private static float RandomBetween(float a, float b) => a + (b - a) * System.Random.Shared.NextSingle();

    // Ear twitches, blush and smile.
    private void StepFace(float dt)
    {
        if (_held != 0) _twitchSide = _held;
        _twitch = Mathf.MoveTowards(_twitch, _held != 0 ? 1f : 0f, dt * 2f);
        if (_twitch > 0f)
        {
            float t = Time.time;
            float wave = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 5f + Mathf.Sin(t * 1.1f))), 3f);     // uneven, so it looks alive
            float twitch = wave * Plugin.EarTwitch.Value * Mathf.SmoothStep(0f, 1f, _twitch);
            _leftEarTwitch.Snap(_leftEarTwitch.Game + twitch * (_twitchSide > 0 ? 1f : 0.25f) * _leftEarTwitch.Max);
            _rightEarTwitch.Snap(_rightEarTwitch.Game + twitch * (_twitchSide < 0 ? 1f : 0.25f) * _rightEarTwitch.Max);
        }
        else
        {
            _leftEarTwitch.Release();
            _rightEarTwitch.Release();
        }

        if (Purr.Level > 0f) _blush.Ease(_blush.Game + Purr.Level * Plugin.Blush.Value * (_blush.Max - _blush.Min));
        else _blush.Release();

        float smile = Mathf.Clamp01((_heldTime - Plugin.SmileDelay.Value) / 1.5f);
        if (smile > 0f) _bot.Expression.AddModifier(Live2DExpression.ExpressionModifierTypeEnum.Happiness, smile, 1.2f);
    }

    // ---------------------------------------------------------------- hair

    // Hair physics also reacts to the hand. The hand appears on an ear at once, and that jump would shake the hair,
    // so physics gets a smoothed hand position.
    public void BeforePhysics(CubismPhysicsController physics)
    {
        if (physics.Pointer != _physics.Pointer) return;
        var hand = _bot.ParamHeadpatX.Parameter;
        _realX = hand.Value;
        if (Time.deltaTime > 0f) _hairX = Mathf.SmoothDamp(_hairX, _realX, ref _hairSpeed, 0.2f, Mathf.Infinity, Time.deltaTime);
        hand.Value = _hairX;
    }

    public void AfterPhysics(CubismPhysicsController physics)
    {
        if (physics.Pointer == _physics.Pointer) _bot.ParamHeadpatX.Parameter.Value = _realX;
    }

    // ---------------------------------------------------------------- drawing

    public void Remember(CubismRenderer renderer, Il2CppStructArray<Vector3> vertices)
    {
        if (_shapes.TryGetValue(renderer.Pointer, out var shape)) shape.Remember(vertices);
    }

    private HeadFrame ReadHead() => new(_bot.HitAreaHeadpat.CubismRenderer.Mesh.vertices);

    public void Paint(CubismRenderController render)
    {
        if (render.Pointer != _render.Pointer) return;
        var head = ReadHead();
        if (!head.Valid) return;
        PaintEars(head);
        PaintHand(head);
    }

    private void PaintEars(HeadFrame head)
    {
        // For a moment after the hand leaves, the model still shows the bent ear, so we keep drawing a straight one.
        if (_handOn != 0 || _settleFrames > 0)
        {
            foreach (var ear in _ears) ear.Paint(head, _handOn, _handShown);
            return;
        }

        foreach (var ear in _ears) ear.Restore();
        if (Mathf.Abs(_bot.ParamHeadpatX.GetRealValue()) > 0.005f) return;     // the game's head pat bends them
        foreach (var ear in _ears) ear.RememberRest(head);
        if (_leftZone == null) Measure(head);
    }

    private void Measure(HeadFrame head)
    {
        _leftZone = _leftFront.Read(head);
        _rightZone = _rightFront.Read(head);
        _mirrorX = (MiddleX(_leftZone) + MiddleX(_rightZone)) / 2f;
        foreach (var ear in _ears) ear.FindNeighbours(head, _mirrorX);
        Plugin.Logger.LogInfo("ears measured, ready");
    }

    private static float MiddleX(Point[] points)
    {
        float min = float.MaxValue, max = float.MinValue;
        foreach (var p in points)
        {
            min = MathF.Min(min, p.X);
            max = MathF.Max(max, p.X);
        }
        return (min + max) / 2f;
    }

    private void PaintHand(HeadFrame head)
    {
        foreach (var shape in _hand)
        {
            if (_handOn < 0) shape.Paint(head, Array.ConvertAll(shape.Read(head), p => new Point(2f * _mirrorX - p.X, p.Y)));
            else shape.Restore();

            if (_handOn != 0) shape.Fade(_handShown);
            else shape.EndFade();
        }
    }
}
