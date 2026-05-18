namespace Keynova.Data
{
    /// <summary>
    /// 多押标签接口：任何实现了此接口的音符，都会被组委会抓取
    /// </summary>
    public interface IPunchable
    {
        Gameplay.PunchGroup CurrentPunchGroup { get; set; }
    }
}