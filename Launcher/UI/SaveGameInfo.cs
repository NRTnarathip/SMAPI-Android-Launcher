using System;

namespace Launcher.UI;

/// <summary>หนึ่ง save ที่เจอในโฟลเดอร์ Saves (โฟลเดอร์ที่มีไฟล์ SaveGameInfo)</summary>
internal sealed class SaveGameInfo
{
    public string Name;
    public string DirectoryPath;
    public DateTime LastWriteTime;

    /// <summary>ชื่อฟาร์มจาก tag farmName; ว่างเมื่อ SaveGameInfo อ่านไม่ได้</summary>
    public string FarmName;

    /// <summary>false เมื่อ SaveGameInfo อ่านไม่ได้หรือไม่มี field วันในเกม</summary>
    public bool HasGameDate;
    public int Day;
    public int Season;
    public int Year;

    public bool HasMoney;
    public long Money;

    /// <summary>millisecondsPlayed ใน SaveGameInfo เป็นมิลลิวินาที</summary>
    public bool HasPlayTime;
    public long PlayTimeMilliseconds;

    /// <summary>farm type จาก whichFarm ในไฟล์ save; -1 = ไม่รู้จัก/อ่านไม่ได้</summary>
    public int FarmType = -1;
}
