using UnityEngine;

namespace CatEarScratches;

// Moves one Live2D parameter (head turn, eyes, ear...) on top of the game's own animation.
// The game sets a target (Value) and every frame moves the model a bit closer to it.
// We set the target too, but remember what the game wanted so we can give the parameter back.
internal sealed class ParamDriver
{
    private readonly Live2DParameter _param;
    private float _game;
    private float? _ours;

    public ParamDriver(Live2DParameter param) => _param = param;

    public float Min => _param.MinimumValue;
    public float Max => _param.MaximumValue;

    // What the game wants. If the target is not what we wrote, the game has changed it.
    public float Game
    {
        get
        {
            float now = _param.Value;
            if (_ours == null || Mathf.Abs(now - _ours.Value) > 0.0001f) _game = now;
            return _game;
        }
    }

    // The game's own smoothing takes the model there.
    public void Ease(float value)
    {
        _game = Game;
        _param.Value = Mathf.Clamp(value, Min, Max);
        _ours = _param.Value;
    }

    // Takes effect in this frame.
    public void Snap(float value)
    {
        Ease(value);
        _param.SetOnlyRealValue(_param.Value);
    }

    public void Release()
    {
        if (_ours == null) return;
        _param.Value = Game;
        _ours = null;
    }
}
