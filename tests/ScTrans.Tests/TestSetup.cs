using System.Runtime.CompilerServices;

namespace ScTrans.Tests;

internal static class TestSetup
{
    /// <summary>Log/config của test ghi vào thư mục tạm, không lẫn vào dữ liệu thật của app.</summary>
#pragma warning disable CA2255 // dùng ModuleInitializer trong project test là có chủ đích
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void Init() =>
        Environment.SetEnvironmentVariable("SCTRANS_DATA_DIR", Path.Combine(Path.GetTempPath(), "scTrans-tests"));
}
