using UnityEngine;

/// <summary>
/// 摄像机跟随组件：让目标物体始终位于摄像机正中心。
/// 原理：每帧把摄像机摆到「目标位置 + 偏移向量」处，再让摄像机看向目标，
/// 目标就一定在屏幕正中心。
///
/// 用法：
/// 1. 把本组件挂到任意物体上（通常挂到要被跟随的角色，或单独建一个空物体当摄像机控制器）。
/// 2. Inspector 里设置 Target（要跟随的物体）和 Offset（偏移向量）。
///    - Target 留空 → 默认跟随挂载本组件的物体自身。
///    - Offset 是「摄像机相对目标的世界坐标偏移」，例如 (0, 8, -10) 表示相机在目标上方 8、后方 10。
/// 3. Follow Camera 留空 → 自动使用场景主摄像机 Camera.main。
/// </summary>
[AddComponentMenu("Cd/Camera/CameraFollow")]
public class CameraFollow : MonoBehaviour
{
    [Header("跟随目标")]
    [Tooltip("要跟随的物体。留空则跟随挂载本组件的物体自身。")]
    public Transform target;

    [Header("偏移向量（世界坐标系）")]
    [Tooltip("摄像机相对目标的位置偏移。例如 (0, 8, -10) 表示相机在目标上方 8、后方 10 的位置。")]
    public Vector3 offset = new Vector3(0f, 8f, -10f);

    [Header("平滑跟随")]
    [Tooltip("开启后摄像机平滑移动；关闭则每帧瞬移到目标位置（完全锁死）。")]
    public bool smooth = true;
    [Tooltip("平滑速度，数值越大跟随越紧。")]
    public float followSpeed = 8f;

    [Header("摄像机")]
    [Tooltip("要控制的摄像机。留空则自动使用场景的主摄像机 Camera.main。")]
    public Camera followCamera;

    private void Awake()
    {
        // 目标未指定时，跟随自己
        if (target == null)
            target = transform;

        // 摄像机未指定时，使用主摄像机
        if (followCamera == null)
            followCamera = Camera.main;
    }

    // 放在 LateUpdate：等本帧所有角色/物体移动完毕后再更新摄像机，避免画面抖动
    private void LateUpdate()
    {
        if (target == null || followCamera == null)
            return;

        // 期望位置 = 目标位置 + 偏移向量
        Vector3 desiredPosition = target.position + offset;

        if (smooth)
        {
            // 帧率无关的平滑插值（不受帧率波动影响）
            float t = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
            followCamera.transform.position = Vector3.Lerp(
                followCamera.transform.position, desiredPosition, t);
        }
        else
        {
            followCamera.transform.position = desiredPosition;
        }

        // 让摄像机看向目标，保证目标始终处于屏幕正中心
        followCamera.transform.LookAt(target.position);
    }
}
