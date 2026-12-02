namespace AHKFolio.Core;

public sealed class Bindings(IHotkeys system)
{
    private readonly Dictionary<Guid, (Chord Key, int Token)> live = [];
    private readonly Dictionary<int, Guid> owners = [];
    private readonly Dictionary<Guid, string> errors = [];
    public Chord? Active(Guid id) => live.TryGetValue(id, out var binding) ? binding.Key : null;
    public Guid? Owner(int token) => owners.TryGetValue(token, out var id) ? id : null;
    public string? Error(Guid id) => errors.GetValueOrDefault(id);

    // Caller persists the resulting intent. On a rejected replacement the old entry stays intact.
    public Entry Apply(Entry old, Chord? key, bool wanted, out string? problem)
    {
        problem = null;
        bool had = live.TryGetValue(old.Id, out var previous);
        if (wanted && key is not { Valid: true })
            throw new ArgumentException("请先设置有效的快捷键。");
        if (wanted && had && previous.Key == key)
            return old;
        int acquired = 0;
        try
        {
            if (wanted)
                acquired = system.Acquire(key!.Value);
            if (had)
                system.Release(previous.Token);
        }
        catch (Exception ex)
        {
            if (acquired != 0)
                system.Release(acquired);
            problem = ex.Message;
            if (had)
                return old;
            errors[old.Id] = problem;
            return old with
            {
                Key = key,
                Wanted = wanted
            };
        }
        if (had)
        {
            live.Remove(old.Id);
            owners.Remove(previous.Token);
        }
        if (wanted)
        {
            live[old.Id] = (key!.Value, acquired);
            owners[acquired] = old.Id;
        }
        errors.Remove(old.Id);
        return old with
        {
            Key = key,
            Wanted = wanted
        };
    }
}
