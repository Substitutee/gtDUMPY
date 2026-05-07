using System;
using System.Diagnostics;
using System.IO;
using ExtremeDumper.Dumping;

PrintBanner();

string processName = AskProcessName();
string dumpFolder = AskDumpFolder();

EnsureFolderExists(dumpFolder);
RunDump(processName, dumpFolder);

static void PrintBanner()
{
    Console.WriteLine("|--------------------------|");
    Console.WriteLine("|got that DUMPY, exe dumper|");
    Console.WriteLine("|--------------------------|");
    Console.WriteLine();
}

static string AskProcessName()
{
    Console.Write("exe that has the dumpy(process name ex 'gorilla tag'): ");
    return Console.ReadLine()?.Trim() ?? string.Empty;
}

static string AskDumpFolder()
{
    const string DefaultDumpPath = @"C:\dumps\";
    Console.Write(@"Drag in dumping folder, leave empty for C:\dumps\ default: ");
    string input = Console.ReadLine()?.Trim() ?? string.Empty;

    // Strip quotes added when dragging folders in
    input = input.Trim('"');

    return string.IsNullOrEmpty(input) ? DefaultDumpPath : input;
}
static void EnsureFolderExists(string folderPath)
{
    if (!Directory.Exists(folderPath))
        Directory.CreateDirectory(folderPath);
}

static void RunDump(string processName, string dumpFolder)
{
    uint processId = ResolveProcessId(processName);
    if (processId == 0)
    {
        Console.WriteLine("process not found?");
        return;
    }
    DumpById(processId, dumpFolder);
}

static uint ResolveProcessId(string processName)
{
    string cleanName = processName.Replace(".exe", string.Empty, StringComparison.OrdinalIgnoreCase);
    Process[] matches = Process.GetProcessesByName(cleanName);
    if (matches.Length == 0)
        return 0;
    return (uint)matches[0].Id;
}

static void DumpById(uint processId, string dumpFolder)
{
    try
    {
        using IDumper dumper = DumperFactory.Create(processId, DumperType.Normal);
        int dumpedCount = dumper.DumpProcess(dumpFolder);

        if (dumpedCount == 0)
        {
            Console.WriteLine("failed to dump. lmao");
            return;
        }

        Console.WriteLine($"dumped {dumpedCount} module(s) to {dumpFolder}");
    }
    catch (Exception ex)
    {
        Console.WriteLine("failed to dump. lmao");
        Console.WriteLine($"reason: {ex.Message}");
    }
}

Console.WriteLine("");
Console.WriteLine("dump is done, to do anotha dump, restart");
Console.WriteLine("press any key to kill");
Console.ReadKey();
