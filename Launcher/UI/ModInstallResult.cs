using System.Collections.Generic;

namespace Launcher.UI;

/// <summary>ผลติดตั้งจาก zip หนึ่งไฟล์: mod ที่ติดตั้งได้พร้อม zip ต้นทาง (ใช้โชว์ใน dialog สรุป)</summary>
internal sealed class ModInstallResult
{
    public string ZipFileName;
    public List<(string Name, string Version)> Mods = new();
}
