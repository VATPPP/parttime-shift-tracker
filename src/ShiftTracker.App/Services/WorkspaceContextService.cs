using ShiftTracker.App.Models;

namespace ShiftTracker.App.Services;

public class WorkspaceContextService
{
    public Workplace? CurrentWorkplace { get; private set; }

    public int CurrentWorkplaceId => CurrentWorkplace?.Id ?? 0;

    public event Action? CurrentWorkplaceChanged;

    public void SetCurrentWorkplace(Workplace workplace)
    {
        ArgumentNullException.ThrowIfNull(workplace);
        CurrentWorkplace = workplace;
        CurrentWorkplaceChanged?.Invoke();
    }

    public async Task<Workplace> EnsureCurrentWorkplaceAsync(DatabaseService databaseService)
    {
        if (CurrentWorkplace is not null && CurrentWorkplace.Id > 0)
        {
            var refreshed = await databaseService.GetWorkplaceByIdAsync(CurrentWorkplace.Id);
            if (refreshed is not null)
            {
                CurrentWorkplace = refreshed;
                return refreshed;
            }
        }

        var activeWorkplaces = await databaseService.GetWorkplacesAsync(includeArchived: false);
        if (activeWorkplaces.Count > 0)
        {
            CurrentWorkplace = activeWorkplaces[0];
            CurrentWorkplaceChanged?.Invoke();
            return CurrentWorkplace;
        }

        var allWorkplaces = await databaseService.GetWorkplacesAsync(includeArchived: true);
        if (allWorkplaces.Count > 0)
        {
            CurrentWorkplace = allWorkplaces[0];
            CurrentWorkplaceChanged?.Invoke();
            return CurrentWorkplace;
        }

        var defaultWorkplace = Workplace.CreateDefault();
        await databaseService.SaveWorkplaceAsync(defaultWorkplace);
        CurrentWorkplace = defaultWorkplace;
        CurrentWorkplaceChanged?.Invoke();
        return defaultWorkplace;
    }
}
