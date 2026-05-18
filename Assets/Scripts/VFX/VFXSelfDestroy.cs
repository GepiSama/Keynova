using UnityEngine;

namespace Keynova.VFX
{
    /// <summary>
    /// 挂载在特效预制体根节点，播放完毕后自动销毁
    /// </summary>
    public class VFXSelfDestroy : MonoBehaviour
    {
        [Tooltip("特效存活时间(秒)，请与你 Animation 动画的总时长保持一致或略长")]
        public float lifeTime = 0.3f;

        void Start()
        {
            // 落地倒计时，时间一到，自动将自身从内存彻底销毁！
            Destroy(gameObject, lifeTime);
        }
    }
}