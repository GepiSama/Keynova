namespace Keynova.Data
{
    /// <summary>
    /// 音符类型枚举 (严格从1开始编号，与JSON谱面对应)
    /// </summary>
    public enum NoteType
    {
        Tap = 1,
        Hold = 2,
        Drag = 3,
        Punch = 4,
        PunchHold = 5,
    }
}