using System;

namespace ExtremeDumper.Dumping;

public enum DumperType
{
    Normal
}

public static class DumperFactory
{
    public static IDumper Create(uint processId, DumperType dumperType)
    {
        return dumperType switch
        {
            DumperType.Normal => new NormalDumper(processId),
            _ => throw new ArgumentOutOfRangeException(nameof(dumperType))
        };
    }
}