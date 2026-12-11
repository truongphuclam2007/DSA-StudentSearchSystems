using StudentIndex.Services;

var (service, skipped) = JsonStorage.Load(Path.Combine(AppContext.BaseDirectory, "seed_data.json"));
Console.WriteLine($"Đã nạp {service.Count} sinh viên, bỏ qua {skipped.Count} dòng.");
foreach (var s in service.ListAll("gpa")) Console.WriteLine(s);
