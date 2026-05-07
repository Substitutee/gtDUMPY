using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading.Tasks;
using dnlib.DotNet;
using dnlib.PE;
using NativeSharp;

namespace ExtremeDumper.Dumping;

sealed unsafe class NormalDumper : DumperBase
{
    public NormalDumper(uint processId) : base(processId) { }

    public override bool DumpModule(nuint moduleHandle, ImageLayout imageLayout, string filePath)
    {
        try
        {
            byte[]? peImage = PEImageDumper.Dump(process, moduleHandle, ref imageLayout);
            if (peImage is null)
                return false;

            peImage = PEImageDumper.ConvertImageLayout(peImage, imageLayout, ImageLayout.File);
            File.WriteAllBytes(filePath, peImage);
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[dump error] {ex.Message}");
            return false;
        }
    }

    public override int DumpProcess(string directoryPath)
    {
        int count = 0;
        ConcurrentDictionary<string, byte[]> fileCache = new(StringComparer.OrdinalIgnoreCase);

        Parallel.ForEach(process.EnumeratePageInfos(), pageInfo =>
        {
            if (!IsValidPage(pageInfo))
                return;

            byte[] page = new byte[Math.Min((int)pageInfo.Size, 0x40000000)];
            if (!process.TryReadBytes(pageInfo.Address, page))
                return;

            for (int i = 0; i < page.Length - 0x200; i++)
            {
                fixed (byte* p = page)
                {
                    if (!MaybePEImage(p + i, page.Length - i))
                        continue;
                }

                ImageLayout imageLayout = i == 0 ? GetProbableImageLayout(page) : ImageLayout.File;
                nuint address = (nuint)pageInfo.Address + (uint)i;

                byte[]? peImage = DumpDotNetModule(process, address, imageLayout, out string fileName);

                if (peImage is null && i == 0)
                {
                    imageLayout = imageLayout == ImageLayout.File ? ImageLayout.Memory : ImageLayout.File;
                    peImage = DumpDotNetModule(process, address, ImageLayout.File, out fileName);
                }

                if (peImage is null)
                    continue;

                Console.WriteLine($"[found] {fileName} at 0x{address:X}");

                fileName = EnsureValidFileName(fileName);
                if (IsSameFile(directoryPath, fileName, peImage, fileCache))
                    continue;

                fileName = EnsureNoRepeatFileName(directoryPath, fileName);
                File.WriteAllBytes(Path.Combine(directoryPath, fileName), peImage);
                count++;
            }
        });

        GC.Collect();
        return count;
    }

    static bool IsValidPage(PageInfo pageInfo)
    {
        return pageInfo.Protection != 0
            && (pageInfo.Protection & MemoryProtection.NoAccess) == 0
            && (ulong)pageInfo.Size <= int.MaxValue;
    }

    static bool MaybePEImage(byte* p, int size)
    {
        try
        {
            byte* pEnd = p + size;

            if (*(ushort*)p != 0x5A4D)
                return false;

            ushort ntOffset = *(ushort*)(p + 0x3C);
            p += ntOffset;
            if (p > pEnd - 4)
                return false;
            if (*(uint*)p != 0x00004550)
                return false;
            p += 0x04;

            if (p + 0x10 > pEnd - 2)
                return false;
            if (*(ushort*)(p + 0x10) == 0)
                return false;
            p += 0x14;

            if (p > pEnd - 2)
                return false;
            if (*(ushort*)p != 0x010B && *(ushort*)p != 0x020B)
                return false;

            return true;
        }
        catch
        {
            return false;
        }
    }

    static ImageLayout GetProbableImageLayout(byte[] firstPage)
    {
        try
        {
            uint imageSize = PEImageDumper.GetImageSize(firstPage, ImageLayout.File);
            return imageSize >= (uint)firstPage.Length ? ImageLayout.Memory : ImageLayout.File;
        }
        catch
        {
            return ImageLayout.Memory;
        }
    }

    static byte[]? DumpDotNetModule(NativeProcess process, nuint address, ImageLayout imageLayout, out string fileName)
    {
        fileName = string.Empty;
        try
        {
            byte[]? data = PEImageDumper.Dump(process, address, ref imageLayout);
            if (data is null)
                return null;

            data = PEImageDumper.ConvertImageLayout(data, imageLayout, ImageLayout.File);

            using PEImage peImage = new PEImage(data, true);
            if (peImage.ImageNTHeaders.OptionalHeader.DataDirectories[14].VirtualAddress == 0)
                return null;

            try
            {
                using ModuleDefMD moduleDef = ModuleDefMD.Load(peImage);
                if (moduleDef is null)
                    return null;
                if (moduleDef.Assembly is not null ? moduleDef.Assembly.Name.Length == 0 : moduleDef.Name.Length == 0)
                    return null;

                fileName = moduleDef.Assembly is not null
                    ? moduleDef.Assembly.Name + (moduleDef.EntryPoint is null ? ".dll" : ".exe")
                    : moduleDef.Name;
            }
            catch
            {
                return null;
            }

            if (string.IsNullOrEmpty(fileName))
                fileName = $"0x{address:X}.dll";

            return data;
        }
        catch
        {
            return null;
        }
    }
}