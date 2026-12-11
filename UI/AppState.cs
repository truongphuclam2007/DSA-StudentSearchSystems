using StudentIndex.Services;
namespace StudentIndex.UI;

public class AppState
{
    private readonly string dataPath;
    public StudentService Service { get; private set; }

    private readonly object saveLock = new();
    private bool saveRequested;
    private bool writerRunning;

    public AppState(string dataPath, string seedPath)
    {
        this.dataPath = dataPath;
        var path = File.Exists(dataPath) ? dataPath : seedPath;
        Service = File.Exists(path) ? JsonStorage.Load(path).Service : new StudentService();
        Prepare(Service);
    }

    private static void Prepare(StudentService service) => _ = Task.Run(service.PrepareSortedLists);

    public void Save()
    {
        lock (saveLock)
        {
            saveRequested = true;
            if (writerRunning) return;
            writerRunning = true;
        }
        _ = Task.Run(WriteLoop);
    }

    private void WriteLoop()
    {
        while (true)
        {
            lock (saveLock)
            {
                if (!saveRequested) { writerRunning = false; return; }
                saveRequested = false;
            }
            try { JsonStorage.Write(JsonStorage.Snapshot(Service), dataPath); }
            catch (Exception e) { Console.Error.WriteLine($"Không lưu được {dataPath}: {e.Message}"); }
        }
    }

    public CsvImportResult ImportCsv(CsvParseResult parsed, ImportMode mode)
    {
        var result = CsvImport.Apply(Service, parsed, mode);
        if (result.Service != Service) Prepare(result.Service);
        Service = result.Service;
        Save();
        return result;
    }
}
