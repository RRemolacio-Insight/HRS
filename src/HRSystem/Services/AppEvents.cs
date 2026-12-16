namespace HRSystem.Services;

/// <summary>Lets pages tell the shell that shared counts (like pending requests) are stale.</summary>
public class AppEvents
{
    public event Action? LeaveChanged;

    public void NotifyLeaveChanged() => LeaveChanged?.Invoke();
}
