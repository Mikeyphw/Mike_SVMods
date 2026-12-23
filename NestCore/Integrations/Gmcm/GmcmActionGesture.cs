namespace Mikew.NestCore.Integrations.Gmcm;

/// <summary>Non-persistent press/release state for a single visible action control.</summary>
internal sealed class GmcmActionGesture
{
    private int? _pressed;
    private bool _pending;

    public void Press(int button, bool eligible)
    {
        if (!eligible)
        {
            Cancel();
            return;
        }

        if (_pressed is null && !_pending)
            _pressed = button;
    }

    public int? PressedButton => _pressed;

    public bool Release(int button, bool eligible)
    {
        if (_pressed != button)
            return false;

        _pressed = null;
        _pending = eligible;
        return eligible;
    }

    public bool TakePending(bool eligible)
    {
        var activate = _pending && eligible;
        _pending = false;
        if (!eligible)
            _pressed = null;
        return activate;
    }

    public void Cancel()
    {
        _pressed = null;
        _pending = false;
    }
}
