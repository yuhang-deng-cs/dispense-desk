using CommunityToolkit.Mvvm.ComponentModel;
using DispenseDesk.Domain;

namespace DispenseDesk.Presentation;

/// <summary>Base for each screen (tab): busy flag, a status line, and safe execution of async work.</summary>
public abstract partial class PageViewModel : ObservableObject
{
    public abstract string Title { get; }

    /// <summary>WPF uses this as the tab's accessible name (screen readers, UI automation).</summary>
    public override string ToString() => Title;

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial string? StatusMessage { get; set; }

    [ObservableProperty]
    public partial bool StatusIsError { get; set; }

    /// <summary>Called when the user switches to this screen, so it shows fresh data.</summary>
    public virtual Task ActivateAsync() => Task.CompletedTask;

    protected void SetStatus(string message, bool isError = false)
    {
        StatusMessage = message;
        StatusIsError = isError;
    }

    /// <summary>
    /// Runs an operation and turns business-rule failures (DomainException) into a red status line
    /// instead of a crash. Anything else is a bug and is left to the app-wide handler.
    /// </summary>
    protected async Task RunAsync(Func<Task> action)
    {
        IsBusy = true;
        try
        {
            await action();
        }
        catch (DomainException ex)
        {
            SetStatus(ex.Message, isError: true);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
