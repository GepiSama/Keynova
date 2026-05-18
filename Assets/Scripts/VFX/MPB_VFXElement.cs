using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(Renderer))]
public class MPB_VFXElement : MonoBehaviour
{
    [Header("✨ 特效直观参数 (可用 Animation 录制)")]
    [ColorUsage(true, true)] // 允许在面板里选 HDR 颜色
    public Color baseColor = Color.white;
    
    [Range(0f, 1f)]
    public float alpha = 1f;
    
    [Range(0f, 1f)]
    public float thickness = 0.1f;
    
    [Header("💎 高级特效开关")]
    public bool enableNeon = false; // 加一个直观的打勾开关！

    // 底层渲染组件与便签条
    private Renderer myRenderer;
    private MaterialPropertyBlock propBlock;

    void Awake()
    {
        myRenderer = GetComponent<Renderer>();
        propBlock = new MaterialPropertyBlock();
    }

    // 使用 LateUpdate 确保动画系统修改完参数后，我们再提交给 GPU
    void LateUpdate()
    {
        // 🛡️ 核心护盾：防编辑器热重载导致变量丢失！
        // 如果发现组件或便签条变成了 null，立刻重新初始化
        if (myRenderer == null || propBlock == null)
        {
            InitComponents();
        }
        // 1. 获取当前便签条
        myRenderer.GetPropertyBlock(propBlock);

        // 2. 将面板上（或者动画修改后）的名字直观的变量，写入便签条
        // 注意：这里的字符串必须和 Shader Graph 里的 Reference 名字一模一样！
        propBlock.SetColor("_BaseColor", baseColor);
        propBlock.SetFloat("_Alpha", alpha);
        propBlock.SetFloat("_Thickness", thickness);
        // 【核心魔法】把 bool 转换成 0 或 1 传给 Shader
        propBlock.SetFloat("_EnableNeon", enableNeon ? 1f : 0f);

        // 3. 贴回给模型
        myRenderer.SetPropertyBlock(propBlock);
    }
    
    // 单独抽离一个初始化函数，保持代码整洁
    private void InitComponents()
    {
        myRenderer = GetComponent<Renderer>();
        propBlock = new MaterialPropertyBlock();
    }
}