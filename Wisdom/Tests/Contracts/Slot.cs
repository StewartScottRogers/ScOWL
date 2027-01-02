namespace ScOWL.Wisdom.Contracts;

/// <summary>Limits the containers that run at once, across the test projects, which are separate processes.
/// A light database takes one place and a heavy one takes them all. A place is a file that one process holds open.</summary>
internal sealed class Slot(List<FileStream> held) : IDisposable
{
    private static readonly int Places =
        int.TryParse(Environment.GetEnvironmentVariable("SCOWL_WISDOM_CONTAINERS"), out int places) && places > 0 ? places : 4;

    public static async Task<Slot> TakeAsync(bool heavy)
    {
        string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "scowl-wisdom-places")).FullName;
        while (true)
        {
            List<FileStream> held = [];
            for (int place = 0; place < Places && (heavy || held.Count == 0); place++)
            {
                try
                {
                    held.Add(new FileStream(Path.Combine(folder, $"{place}"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
                }
                catch (IOException)
                {
                    // Another project holds this one.
                }
            }

            Slot slot = new(held);
            if (held.Count == (heavy ? Places : 1))
            {
                return slot;
            }

            // Given back, so that two heavy databases cannot each wait for what the other holds.
            slot.Dispose();
            await Task.Delay(Random.Shared.Next(500, 1500));
        }
    }

    public void Dispose()
    {
        foreach (FileStream file in held)
        {
            file.Dispose();
        }
    }
}
