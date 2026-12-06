namespace LaunchPlanner.Core.Persistence;

// Al primo avvio la cartella dei dati riceve i file distribuiti con il programma.
// Una cartella che contiene già qualcosa appartiene all'utente e non viene toccata
public static class DataFolderSeeder
{
    // Restituisce true se i file sono stati copiati; openAsset apre un file distribuito con il programma
    public static bool Seed(string folder, IEnumerable<string> fileNames, Func<string, Stream> openAsset)
    {
        if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
            return false;

        Directory.CreateDirectory(folder);
        foreach (var name in fileNames)
            Copy(openAsset, name, Path.Combine(folder, Path.GetFileName(name)));
        return true;
    }

    // CreateNew: un file comparso nel frattempo non viene mai sovrascritto
    private static void Copy(Func<string, Stream> openAsset, string name, string destination)
    {
        using var source = openAsset(name);
        using var target = new FileStream(destination, FileMode.CreateNew, FileAccess.Write);
        source.CopyTo(target);
    }
}
