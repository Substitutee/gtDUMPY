using System;
using dnlib.PE;

namespace ExtremeDumper.Dumping;

public interface IDumper : IDisposable
{
    bool DumpModule(nuint moduleHandle, ImageLayout imageLayout, string filePath);
    int DumpProcess(string directoryPath);
}