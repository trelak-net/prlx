// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>Slot zero is the automatic checkpoint. Slot one keeps the original manual save path.</summary>
public sealed class SaveSlots(string directory, Scenario basis)
{
    public const int Count = 30;
    public string FileName(int slot) => Path.Combine(directory, slot switch
    {
        0 => "earth-checkpoint.json",
        1 => "earth.json",
        >= 2 and <= Count => FormattableString.Invariant($"flight-{slot:00}.json"),
        _ => throw new ArgumentOutOfRangeException(nameof(slot))
    });

    public sealed record Entry(int Slot, DateTime Modified, FlightSession? Game);
    public IEnumerable<Entry> Read()
    {
        for (int slot = 0; slot <= Count; slot++)
        {
            string path = FileName(slot);
            if (!File.Exists(path)) continue;
            FlightSession? game;
            try { game = FlightSession.Load(basis, path); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                game = null;
            }
            yield return new(slot, File.GetLastWriteTimeUtc(path), game);
        }
    }
}
