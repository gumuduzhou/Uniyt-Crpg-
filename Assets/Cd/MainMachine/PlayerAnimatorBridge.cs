using UnityEngine;

/// <summary>
/// 真实动画桥接：把玩家控制状态机的状态同步到角色身上的 Animator。
///
/// 对应你 Animator Controller 里的两个小写 bool 参数：
///   - "idle"：true 表示待机
///   - "move"：true 表示移动
/// 两个参数永远保持互斥（一个 true 另一个就是 false），
/// 这样不管你的过渡条件用的是哪个参数，都能正确切换。
/// </summary>
public class AnimatorPlayerAnimator : IPlayerAnimator
{
    private readonly Animator animator;

    /// <param name="animator">角色身上的 Animator 组件（含你的 idle/move 参数的那个 Controller）</param>
    public AnimatorPlayerAnimator(Animator animator)
    {
        this.animator = animator;
    }

    public void SetState(PlayerStateType state)
    {
        if (animator == null) return;   // 没挂 Animator 就静默跳过，不报错刷屏

        // idle 状态：idle=true, move=false；move 状态：反过来
        bool isIdle = (state == PlayerStateType.idle);
        animator.SetBool("idle", isIdle);
        animator.SetBool("move", !isIdle);
    }
}
