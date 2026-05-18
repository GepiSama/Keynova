using UnityEngine;
using Keynova.Data;
using Keynova.Managers;

namespace Keynova.Gameplay
{
    /// <summary>
    /// 特效工具类：提供纯净的静态方法，供各个系统随地调用生成特效，彻底解耦
    /// </summary>
    public static class HitVFXUtil
    {
        /// <summary>
        /// 在指定坐标播放对应的判定爆点特效
        /// </summary>
        /// <param name="judgment">判定结果 (决定用什么颜色的特效)</param>
        /// <param name="position">生成的世界坐标</param>
        public static void PlayHitEffect(JudgmentType judgment, Vector3 position)
        {
            // Miss 或者军火库没建好，直接拦截
            if (judgment == JudgmentType.Miss || VFXManager.Instance == null) return;

            // 1. 向军火库申请对应的预制体图纸
            GameObject prefabToSpawn = VFXManager.Instance.GetHitVFXPrefab(judgment);

            if (prefabToSpawn != null)
            {
                // 2. 实例化烟花 (Quaternion.identity 保持预制体原有的旋转朝向)
                Object.Instantiate(prefabToSpawn, position, Quaternion.identity);
                
                // 未来如果你做了对象池，直接把上面这句改成：
                // ObjectPoolManager.Spawn(prefabToSpawn, position, Quaternion.identity);
            }
        }
    }
}