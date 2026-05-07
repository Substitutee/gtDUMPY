using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Text;
using dnlib.PE;
using NativeSharp;

namespace ExtremeDumper.Dumping;

abstract class DumperBase : IDumper
{
    protected readonly NativeProcess process;

    protected DumperBase(uint processId)
    {
        process = NativeProcess.Open(processId, ProcessAccess.MemoryRead | ProcessAccess.QueryInformation);
    }

    public abstract bool DumpModule(nuint moduleHandle, ImageLayout imageLayout, string filePath);
    public abstract int DumpProcess(string directoryPath);

    protected static string EnsureValidFileName(string fileName)
    {
        if (string.IsNullOrEmpty(fileName))
            return string.Empty;

        char[] invalidChars = Path.GetInvalidFileNameChars();
        StringBuilder result = new StringBuilder(fileName.Length);
        foreach (char c in fileName)
        {
            if (!invalidChars.Contains(c))
                result.Append(c);
        }
        return result.ToString();
    }

    protected static bool IsSameFile(string directoryPath, string fileName, byte[] data, ConcurrentDictionary<string, byte[]> cache)
    {
        string filePath = Path.Combine(directoryPath, fileName);
        if (!File.Exists(filePath))
        {
            cache[fileName] = data;
            return false;
        }

        if (!cache.TryGetValue(fileName, out byte[]? original))
        {
            original = File.ReadAllBytes(filePath);
            cache.TryAdd(fileName, original);
        }

        if (data.Length != original.Length)
            return false;

        for (int i = 0; i < data.Length; i++)
        {
            if (data[i] != original[i])
                return false;
        }

        return true;
    }

    protected static string EnsureNoRepeatFileName(string directoryPath, string fileName)
    {
        int count = 1;
        string nameWithoutExt = Path.GetFileNameWithoutExtension(fileName);
        string ext = Path.GetExtension(fileName);
        string filePath;
        while (File.Exists(filePath = Path.Combine(directoryPath, fileName)))
        {
            count++;
            fileName = $"{nameWithoutExt} ({count}){ext}";
        }
        return fileName;
    }

    public virtual void Dispose()
    {
        process.Dispose();
    }
}