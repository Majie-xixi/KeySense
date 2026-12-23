using CommunityToolkit.Mvvm.ComponentModel;
using KeySense.Core;

namespace KeySense.App;

public sealed partial class PracticeModel(ITrainer trainer) : ObservableObject
{
    public ITrainer Trainer=>trainer;
    [ObservableProperty] private Snapshot state=trainer.Read();
    public void Refresh()=>State=trainer.Read();
    public async Task Send(string action)
    {
        var task=trainer.Dispatch(action);
        if(!task.IsCompleted) Refresh();
        await task;
        Refresh();
    }
}
