using UnityEngine;
using Keynova.Data;

namespace Keynova.Managers
{
    /// <summary>
    /// 全局特效管理器：专门负责存储、管理和对象池化视觉特效预制体
    /// </summary>
    public class VFXManager : MonoBehaviour
    {
        public static VFXManager Instance { get; private set; }

        [Header("打击特效预制体")]
        public GameObject vfxPerfectPlusPrefab;
        public GameObject vfxPerfectPrefab;
        public GameObject vfxGoodPrefab;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        /// <summary>
        /// 根据判定类型，返回对应的特效图纸
        /// </summary>
        public GameObject GetHitVFXPrefab(JudgmentType judgment)
        {
            return judgment switch
            {
                JudgmentType.PerfectP => vfxPerfectPlusPrefab,
                JudgmentType.Perfect => vfxPerfectPrefab,
                JudgmentType.Good => vfxGoodPrefab,
                _ => null
            };
        }
    }
}
