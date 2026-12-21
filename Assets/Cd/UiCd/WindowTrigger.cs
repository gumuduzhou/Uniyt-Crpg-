using UnityEngine;

// 窗口触发助手：挂在按钮（或任意物体）上，
// 在 Inspector 的 Button.OnClick 里选这个脚本的 OpenWindow() / CloseWindow() 即可。
// 因为窗口不再是独立状态（它是 Playing 的内部子视图），
// 所以不能用 StateButton 去切状态，而是调 UIManager.SetWindowMode。
public class WindowTrigger : MonoBehaviour
{
    // 打开窗口：隐藏 Playing 主 UI（gameplayRoot）+ Playing 专属组（windowHideGroup，含按钮等）
    public void OpenWindow()  => UIManager.Instance?.SetWindowMode(true);

    // 关闭窗口：恢复 Playing 主 UI + Playing 专属组
    public void CloseWindow() => UIManager.Instance?.SetWindowMode(false);
}
