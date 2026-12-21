using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 用 Unity 新输入系统（Assets/PlayerInput/Player.inputactions）实现的玩家输入源。
///
/// 动作 "PlayerMove / New action" 是 Value(Vector2) 类型，WASD 会被合成成一个二维向量：
///   W → (0, 1) 上      S → (0, -1) 下
///   A → (-1, 0) 左     D → (1, 0) 右
///
/// 状态机每帧调用 MoveDirection 读取这个向量；HasMoveInput 用它判断"现在有没有输入"。
/// （生成出来的类名是 @Player，因为资产名叫 Player，和类名冲突，所以加 @ 转义。）
/// </summary>
public class NewInputPlayerSource : IPlayerInputSource
{
    private readonly @Player actions;

    public NewInputPlayerSource()
    {
        actions = new @Player();   // 创建输入资产实例
        actions.Enable();          // 启用全部 Action Map，开始接收 WASD
    }

    /// <summary>当前移动向量（没按键时为 (0,0)）。</summary>
    public Vector2 MoveDirection => actions.@PlayerMove.@Newaction.ReadValue<Vector2>();

    /// <summary>是否有移动输入：向量长度大于一个很小阈值才算"有"。</summary>
    public bool HasMoveInput => MoveDirection.sqrMagnitude > 1e-4f;

    /// <summary>离开游玩状态时调用，关闭输入，避免输入资产一直挂在内存里。</summary>
    public void Disable() => actions?.Disable();
}
