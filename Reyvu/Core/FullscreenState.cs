namespace Reyvu.Core;

public sealed class FullscreenChromeState
{
    public TimeSpan InactivityTimeout { get; }
    public bool IsFullscreen { get; private set; }
    public bool ChromeVisible { get; private set; } = true;
    public bool IsDragging { get; private set; }
    public bool IsMenuOpen { get; private set; }
    public DateTime LastActivityUtc { get; private set; }

    public FullscreenChromeState(TimeSpan? inactivityTimeout = null)
    {
        InactivityTimeout = inactivityTimeout ?? TimeSpan.FromSeconds(3);
    }

    public bool EnterFullscreen(DateTime nowUtc)
    {
        IsFullscreen = true;
        IsDragging = false;
        IsMenuOpen = false;
        LastActivityUtc = nowUtc;
        bool changed = !ChromeVisible;
        ChromeVisible = true;
        return changed;
    }

    public bool ExitFullscreen()
    {
        IsFullscreen = false;
        IsDragging = false;
        IsMenuOpen = false;
        bool changed = !ChromeVisible;
        ChromeVisible = true;
        return changed;
    }

    public bool NotifyActivity(DateTime nowUtc)
    {
        LastActivityUtc = nowUtc;
        if (!IsFullscreen || ChromeVisible) return false;
        ChromeVisible = true;
        return true;
    }

    public bool SetDragging(bool dragging, DateTime nowUtc)
    {
        bool wasDragging = IsDragging;
        IsDragging = dragging;
        if (dragging)
        {
            LastActivityUtc = nowUtc;
            if (IsFullscreen && !ChromeVisible)
            {
                ChromeVisible = true;
                return true;
            }
            return false;
        }
        if (wasDragging) LastActivityUtc = nowUtc;
        return false;
    }

    public bool SetMenuOpen(bool open, DateTime nowUtc)
    {
        bool wasOpen = IsMenuOpen;
        IsMenuOpen = open;
        if (open)
        {
            LastActivityUtc = nowUtc;
            if (IsFullscreen && !ChromeVisible)
            {
                ChromeVisible = true;
                return true;
            }
            return false;
        }
        if (wasOpen) LastActivityUtc = nowUtc;
        return false;
    }

    public bool Evaluate(DateTime nowUtc)
    {
        if (!IsFullscreen)
        {
            if (!ChromeVisible)
            {
                ChromeVisible = true;
                return true;
            }
            return false;
        }
        if (IsDragging || IsMenuOpen)
        {
            LastActivityUtc = nowUtc;
            if (!ChromeVisible)
            {
                ChromeVisible = true;
                return true;
            }
            return false;
        }
        if (ChromeVisible && nowUtc - LastActivityUtc >= InactivityTimeout)
        {
            ChromeVisible = false;
            return true;
        }
        return false;
    }
}

public sealed class PointerMotionTracker
{
    readonly int thresholdPx;
    bool hasSample;
    int lastX, lastY;

    public PointerMotionTracker(int thresholdPx = 2)
    {
        this.thresholdPx = Math.Max(1, thresholdPx);
    }

    public void Reset() => hasSample = false;

    public void Seed(int x, int y)
    {
        lastX = x;
        lastY = y;
        hasSample = true;
    }

    public bool Update(int x, int y)
    {
        if (!hasSample)
        {
            Seed(x, y);
            return false;
        }
        if (Math.Abs(x - lastX) >= thresholdPx || Math.Abs(y - lastY) >= thresholdPx)
        {
            lastX = x;
            lastY = y;
            return true;
        }
        return false;
    }
}
