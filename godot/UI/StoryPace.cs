using Godot;

namespace DragonRidge;

public partial class Main
{
    private const float PaceX = 114f;
    private const float PaceY = 692f;
    private const float PaceWidth = 580f;
    private const float PaceBarY = 728f;
    private const float PaceBarHeight = 4f;

    private double _paceTotal;
    private double _paceLeft;
    private ColorRect? _paceBar;

    private void StoryPace(int milliseconds)
    {
        _paceTotal = milliseconds / 1000.0;
        _paceLeft = _paceTotal;

        var hint = Type("自动播放    空格 / 回车 立即继续", PaceX, PaceY, PaceWidth, 28, 16, Amber);
        hint.MouseFilter = Control.MouseFilterEnum.Ignore;

        var track = Rect(PaceX, PaceBarY, PaceWidth, PaceBarHeight, new Color(0.06f, 0.14f, 0.16f, 0.9f));
        track.MouseFilter = Control.MouseFilterEnum.Ignore;

        _paceBar = Rect(PaceX, PaceBarY, PaceWidth, PaceBarHeight, Amber.Lightened(0.22f));
        _paceBar.MouseFilter = Control.MouseFilterEnum.Ignore;
    }

    private void TickStoryPace(double delta)
    {
        if (_paceBar == null || _locked) return;
        _paceLeft -= delta;
        if (_paceLeft <= 0)
        {
            _paceBar = null;
            Advance(() => _game.ReadPage());
            return;
        }

        _paceBar.Size = new Vector2((float)(PaceWidth * (_paceLeft / _paceTotal)), PaceBarHeight);
    }
}
