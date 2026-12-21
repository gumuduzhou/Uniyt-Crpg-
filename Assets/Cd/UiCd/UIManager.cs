using UnityEngine;
using System;
using System.Collections;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance;        // 全局访问点

    [SerializeField] private GameObject gameplayRoot;   // Playing 主视图的根：窗口打开时整体隐藏
    [SerializeField] private GameObject inventoryPanel;
    [SerializeField] private GameObject escMenuPanel;
    [SerializeField] private GameObject dialoguePanel;

    // ★ 改名：windowHideGroup（保留 window 前缀）。把“按钮的父物体 / Playing 专属物体的总容器”拖进来。
    //   它的所有子物体 = 进入窗口(或非 Playing)时才想隐藏的东西（比如背包按钮、ESC 按钮等）。
    //   进入窗口子视图、或切到非 Playing 状态时整体失活；回到 Playing 且非窗口时整体激活。
    [SerializeField] private GameObject windowHideGroup;

    // ★ 当前是否处于“窗口子视图”：窗口是 Playing 的内部翻转视图（不是独立状态）。
    //   true = 正在看窗口；false = 正在看普通 Playing 画面。状态机始终停留在 Playing。
    private bool windowMode = false;

    [Header("对话气泡滑入动画")]
    [Tooltip("滑入总时长（秒），越大越慢")]
    public float slideDuration = 0.6f;
    [Tooltip("从右侧多远处开始滑入（像素）。调大可让它从屏幕外完全进来")]
    public float slideDistance = 1000f;
    [Tooltip("对话播到 end 后，先停顿多久（秒）再反向滑出。调大=最后一句停留更久")]
    public float endHoldDuration = 3f;

    private Coroutine slideCoroutine;          // 正在跑的滑入协程，避免重复叠加
    [SerializeField] private RectTransform dialogueBox;   // 真正要滑入的子物体：DialoguePanel 下的 "UiSpeak"。可直接拖入，最稳。

    // —— 滑入状态对外暴露，供对话逻辑判断"盒子是否还在动" ——
    public bool IsSliding { get; private set; } = false;
    // 滑入彻底结束时的通知（只触发一次，用后清空，避免泄漏）
    public event Action OnSlideInComplete;

    void Awake()
    {
        Instance = this;
        // 优先用直接拖入的 dialogueBox 引用；没拖再按名字找（兼容旧场景）。
        // 注意：Transform.Find 只能找“直接子物体”，UiSpeak 一旦被套进别的容器就会找不到 → 滑入静默失效。
        // 因此这里用递归查找兜底，层级怎么变都能找到。
        if (dialogueBox == null && dialoguePanel != null)
            dialogueBox = FindDeepChild(dialoguePanel.transform, "UiSpeak")?.GetComponent<RectTransform>();
        if (dialogueBox == null)
            Debug.LogWarning("[UIManager] 没找到 UiSpeak（滑入动画的目标气泡）！滑入动画将不会播放。" +
                "请确认 DialoguePanel 下存在名为 UiSpeak 的子物体，或把该气泡直接拖进 UIManager 的 dialogueBox 字段。");

        // 初始化视图：默认处于 Playing 视图（窗口关闭），保证开局状态正确，不依赖场景里物体初始开关
        if (gameplayRoot != null)    gameplayRoot.SetActive(!windowMode);   // Playing 主 UI 默认显示
        if (windowHideGroup != null) windowHideGroup.SetActive(!windowMode); // Playing 专属组默认显示
    }

    // 递归查找：解决 Transform.Find 只能找直接子物体的限制（UiSpeak 即使被包在容器里也能找到）
    private static Transform FindDeepChild(Transform root, string name)
    {
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            var r = FindDeepChild(root.GetChild(i), name);
            if (r != null) return r;
        }
        return null;
    }

    public void ShowOnly(GameStateType type)
    {
        inventoryPanel.SetActive(type == GameStateType.Inventory);
        escMenuPanel.SetActive(type == GameStateType.EscMenu);
        bool showDialogue = (type == GameStateType.Dialogue);
        dialoguePanel.SetActive(showDialogue);   // 面板容器只是显隐，不动位置
        // 注意：窗口子视图（windowHideGroup）不由这里直接控制“开”，它属于 Playing 的内部翻转视图，
        //       由 SetWindowMode() 控制（见下）。这里只负责顶层状态切换时它的“失活”。

        // ★ Playing 专属组（windowHideGroup，含按钮等子物体）显隐：
        //   规则：只有“当前是 Playing 状态 且 没开窗口”才整体显示；
        //   窗口子视图、以及 Inventory/EscMenu/Dialogue 等非 Playing 状态一律整体失活。
        bool showPlayingGroup = (type == GameStateType.Playing) && !windowMode;
        if (windowHideGroup != null) windowHideGroup.SetActive(showPlayingGroup);

        Debug.Log($"[UIManager] ShowOnly({type}) -> Playing专属组显示={showPlayingGroup}（windowMode={windowMode}）");

        // 先停掉可能还在跑的旧滑入，再按需重新滑入
        if (slideCoroutine != null) { StopCoroutine(slideCoroutine); slideCoroutine = null; }
        if (showDialogue) StartSlideIn();
    }

    // ★ 进入 / 退出“窗口”子视图：窗口是 Playing 的内部翻转视图，状态机始终停留在 Playing，不触发状态切换。
    //   on = true ：切换到窗口视图 —— 隐藏 Playing 主 UI（gameplayRoot）与 Playing 专属组（windowHideGroup，含菜单按钮等）。
    //   on = false：切换回 Playing 视图 —— 恢复二者。
    //   用法：在按钮/交互里调 UIManager.Instance.SetWindowMode(true) 打开窗口、SetWindowMode(false) 关闭。
    //   注：windowHideGroup 里放的是“只在 Playing 才出现”的物体（如菜单按钮），进入窗口或非 Playing 状态会自动整体失活。
    public void SetWindowMode(bool on)
    {
        windowMode = on;
        // 窗口是 Playing 的翻转视图，二者互斥：开窗口就隐藏 Playing 主视图与 Playing 专属组，关窗口就恢复。
        if (gameplayRoot != null)    gameplayRoot.SetActive(!on);
        if (windowHideGroup != null) windowHideGroup.SetActive(!on);

        Debug.Log($"[UIManager] SetWindowMode({on}) -> Playing专属组显示={!on}");
    }

    // 触发滑入动画（只作用于 UiSpeak 子物体）
    private void StartSlideIn()
    {
        if (dialogueBox == null) return;        // 没找到 UiSpeak 就不滑，避免报错
        IsSliding = true;                       // ★ 标记"正在滑入"，对话逻辑据此延迟显示文字
        slideCoroutine = StartCoroutine(SlideInCoroutine());
    }

    // 让 UiSpeak 从右侧滑到它在编辑器里摆好的目标位置
    private IEnumerator SlideInCoroutine()
    {
        // 目标位置 = UiSpeak 在编辑器里原本摆好的位置（即"指定位置"）
        Vector2 targetPos = dialogueBox.anchoredPosition;

        // 起点 = 目标位置往右挪 slideDistance 像素（在屏幕右侧外/边缘）
        dialogueBox.anchoredPosition = targetPos + new Vector2(slideDistance, 0f);

        float t = 0f;
        while (t < slideDuration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / slideDuration);   // 0→1 的进度
            float e = k * k * (3f - 2f * k);               // smoothstep 缓动，进出更顺滑
            // 从起点逐渐往目标收：剩余距离 = slideDistance * (1 - e)
            dialogueBox.anchoredPosition = targetPos + new Vector2(slideDistance * (1f - e), 0f);
            yield return null;                             // 每帧更新一点，形成动画
        }

        dialogueBox.anchoredPosition = targetPos;   // 收尾精确对齐，消除浮点误差
        slideCoroutine = null;
        IsSliding = false;                          // ★ 滑入彻底结束
        OnSlideInComplete?.Invoke();                // 通知外界（如对话逻辑）可以开始显示文字了
        OnSlideInComplete = null;                  // 单次消费，清空订阅避免泄漏
    }

    // 对话播到 end 时调用：先停顿 endHoldDuration 秒，再把 UiSpeak 反向滑回右侧，最后回调 onFinished
    // （onFinished 通常就是切换回 Playing 状态、隐藏面板）
    public void PlayEndSequence(System.Action onFinished)
    {
        if (slideCoroutine != null) { StopCoroutine(slideCoroutine); slideCoroutine = null; }
        slideCoroutine = StartCoroutine(EndSequenceCoroutine(onFinished));
    }

    private IEnumerator EndSequenceCoroutine(System.Action onFinished)
    {
        // 1) 停顿：让最后一句台词留在屏幕上
        yield return new WaitForSeconds(endHoldDuration);

        // 2) 反向滑出（UiSpeak 回到右侧外）
        yield return StartCoroutine(SlideOutCoroutine());

        // 3) 收尾 + 通知外界结束（切换状态、隐藏面板）
        IsSliding = false;
        slideCoroutine = null;
        onFinished?.Invoke();
    }

    // 让 UiSpeak 从当前位置（屏幕内）滑回右侧外，方向与滑入相反
    private IEnumerator SlideOutCoroutine()
    {
        if (dialogueBox == null) yield break;
        Vector2 startPos = dialogueBox.anchoredPosition;                 // 当前在屏幕内的位置
        Vector2 endPos = startPos + new Vector2(slideDistance, 0f);      // 目标：右侧外
        IsSliding = true;

        float t = 0f;
        while (t < slideDuration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / slideDuration);
            float e = k * k * (3f - 2f * k);                            // 同样的 smoothstep 缓动
            dialogueBox.anchoredPosition = Vector2.Lerp(startPos, endPos, e);
            yield return null;
        }
        dialogueBox.anchoredPosition = endPos;                          // 精确对齐到右侧外
    }
}
