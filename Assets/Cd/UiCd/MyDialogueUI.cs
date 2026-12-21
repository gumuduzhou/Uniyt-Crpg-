using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;
using System;
using System.Collections;
using System.Collections.Generic;

public class MyDialogueUI : DialogueUI
{
    [Header("滚动容器")]
    public ScrollRect scrollRect;
    public Transform contentRoot;
    public GameObject dialogueLinePrefab;
    public GameObject choiceButtonPrefab;
    public Button continueOverlay;

    [Header("效果参数")]
    public float typingSpeed = 0.02f;
    public float fadeDuration = 0.3f;
    [Tooltip("每句对话之间的固定间距（像素）")]
    public float lineSpacing = 10f;
    [Tooltip("滚轮一次滚动的量（越大滚得越多，像翻小说）")]
    public float scrollWheelSensitivity = 30f;
    [Tooltip("一句话输出完后，等待多少秒再输出下一句话（默认 0.5 秒，可在 Inspector 自定义）")]
    public float lineDelay = 0.5f;

    [Header("骰子图片显示")]
    [Tooltip("骰子 1~6 面的图片，按 点数1,2,3,4,5,6 的顺序拖入（索引0=点数1）。留空则退回文本显示")]
    public Sprite[] diceFaceSprites;        // 6 张图，索引 = 点数-1
    [Tooltip("单颗骰子图片的显示尺寸（像素）")]
    public float diceSize = 64f;
    [Tooltip("多颗骰子之间的间隔（像素）")]
    public float diceSpacing = 12f;
    [Tooltip("投掷时快速翻面的总时长（秒），给人'正在掷骰'的感觉")]
    public float diceRollDuration = 2f;
    [Tooltip("投掷过程中每隔多少秒翻一次面（越小翻得越快）")]
    public float diceFlipInterval = 0.06f;

    private RectTransform contentRT;
    private bool acceptTap = false;       // 当前是否允许"轻点任意处=继续"（选项阶段为 false）
    private bool isTyping = false;
    private bool isBuffering = false;       // 强制显示全文后，等待"内部加载时间"
    private bool hasAdvanced = false;       // 防止同一句重复触发下一句
    private bool awaitingTapContinue = false;  // 是否处于"轻点即可继续"待命态（普通续播自动触发，骰子定格后需轻点）
    private string currentFullText = "";
    private Action pendingContinue;
    private Coroutine typingCoroutine;
    private Coroutine bufferCoroutine;      // 内部加载时间计时器
    private Coroutine diceRollCoroutine;    // 骰子投掷翻面动画计时器
    private Coroutine advanceCoroutine;     // 自动续播前的"句间停顿"计时器
    private TextMeshProUGUI currentLineText;
    private CanvasGroup currentLineCG;
    private Action onRevealDone;            // 本行台词"彻底显示完"后要执行的后续动作（如出选项）
    private List<ChoiceData> pendingChoices;   // 暂存选项，等台词打完再生成按钮
    private Action<ChoiceData> pendingOnPick;

    void Start()
    {
        contentRT = contentRoot as RectTransform;
        EnsureContentLayout();

        // —— 鼠标拖动 + 滚轮灵敏度 + 仅垂直滚动 ——
        if (scrollRect != null)
        {
            scrollRect.horizontal = false;                          // 禁止左右拖动
            scrollRect.vertical = true;                             // 只允许上下拖动
            scrollRect.scrollSensitivity = scrollWheelSensitivity;  // 滚轮一次滚一大段（小说感）

            // 把全屏"点击继续"遮罩设为"不拦截射线"，
            // 这样鼠标拖动能穿透它、直接交给 ScrollRect 做原生上下拖动
            var ovImg = continueOverlay != null ? continueOverlay.GetComponent<Image>() : null;
            if (ovImg != null) ovImg.raycastTarget = false;

            // 在滚动区域挂一个"轻点=继续"转发器：
            // 几乎不移动才算单击续播；一旦拖动就交给 ScrollRect 滚动，互不冲突
            var tap = scrollRect.gameObject.GetComponent<DialogueTapForwarder>();
            if (tap == null) tap = scrollRect.gameObject.AddComponent<DialogueTapForwarder>();
            tap.onTap = OnContinueTapped;
        }
    }

    // 确保滚动内容容器按"从上往下、带间距"自动排布并自适应高度
    private void EnsureContentLayout()
    {
        if (contentRoot == null) return;
        var vlg = contentRoot.GetComponent<VerticalLayoutGroup>();
        if (vlg == null) vlg = contentRoot.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = lineSpacing;
        vlg.childAlignment = TextAnchor.UpperLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var csf = contentRoot.GetComponent<ContentSizeFitter>();
        if (csf == null) csf = contentRoot.gameObject.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    public override void ShowLine(string speaker, string text)
    {
        // 重置本句状态（关键，否则上一句的 buffer 会串到下一句）
        if (typingCoroutine != null) StopCoroutine(typingCoroutine);
        if (bufferCoroutine != null) StopCoroutine(bufferCoroutine);
        if (advanceCoroutine != null) StopCoroutine(advanceCoroutine);
        isTyping = true;
        isBuffering = false;
        hasAdvanced = false;
        awaitingTapContinue = false;   // 新一句开始，尚未进入"可轻点继续"待命
        onRevealDone = null;        // 清掉上一句残留的"显示后动作"
        pendingChoices = null;      // 清掉上一节点残留的选项
        pendingOnPick = null;

        var lineObj = Instantiate(dialogueLinePrefab, contentRoot);
        ConfigureLineLayout(lineObj);   // ★ 关键：让这一行正确上下排列并随文本长高

        var speakerText = lineObj.transform.Find("SpeakerText").GetComponent<TextMeshProUGUI>();
        currentLineText = lineObj.transform.Find("LineText").GetComponent<TextMeshProUGUI>();
        currentLineCG = lineObj.GetComponent<CanvasGroup>();
        currentFullText = text;

        speakerText.text = speaker;
        currentLineText.text = "";

        RebuildAndScroll();
        typingCoroutine = StartCoroutine(RevealLine(text));
    }

    // 让 DialogueLine 实例自动按 说话人/正文 上下排列，并随内容自适应高度
    private void ConfigureLineLayout(GameObject lineObj)
    {
        var vlg = lineObj.GetComponent<VerticalLayoutGroup>();
        if (vlg == null) vlg = lineObj.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(8, 8, 4, 10);
        vlg.spacing = 4;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = false;
        vlg.childForceExpandHeight = false;

        var csf = lineObj.GetComponent<ContentSizeFitter>();
        if (csf == null) csf = lineObj.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        SetupTextChild(lineObj.transform, "SpeakerText", 22, new Color(1f, 0.81f, 0.42f, 1f), 24);
        SetupTextChild(lineObj.transform, "LineText", 28, Color.white, 40);
    }

    // 修正文本子物体的锚点、字号、颜色、对齐，并给足最小高度
    private void SetupTextChild(Transform root, string name, float fontSize, Color color, float minH)
    {
        var t = root.Find(name);
        if (t == null) return;
        var rt = t as RectTransform;
        rt.anchorMin = new Vector2(0, 1);
        rt.anchorMax = new Vector2(1, 1);
        rt.anchoredPosition = Vector2.zero;
        rt.pivot = new Vector2(0, 1);
        rt.sizeDelta = new Vector2(0, minH);

        var tmp = t.GetComponent<TextMeshProUGUI>();
        if (tmp != null)
        {
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.TopLeft;
            tmp.enableWordWrapping = true;
        }

        var le = t.GetComponent<LayoutElement>();
        if (le == null) le = t.gameObject.AddComponent<LayoutElement>();
        le.minHeight = minH;
        le.preferredHeight = -1;   // -1 = 由 TMP 自身按换行后的实际高度决定
    }

    // 立刻重排布局并把滚动条拉到最底部（显示最新一句）
    private void RebuildAndScroll()
    {
        if (contentRT != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRT);
        if (scrollRect != null)
            scrollRect.verticalNormalizedPosition = 0;
    }

    private IEnumerator RevealLine(string fullText)
    {
        isTyping = true;
        currentLineCG.alpha = 0;
        float t = 0;
        while (t < 1f)
        {
            t += Time.deltaTime / fadeDuration;
            currentLineCG.alpha = Mathf.Clamp01(t);
            yield return null;
        }

        currentLineText.text = "";
        foreach (char c in fullText)
        {
            currentLineText.text += c;
            RebuildAndScroll();   // 打字过程中内容长高，跟着滚到底
            yield return new WaitForSeconds(typingSpeed);
        }
        isTyping = false;
        OnRevealFinished();   // 自然播完 → 触发"显示后动作"或"自动下一句"
    }

    // 一行台词"彻底显示完"的统一出口：
    //  - 若有等待台词播完的后续动作（如出选项），先执行它；
    //  - 否则才走"自动下一句"（你要的"彻底说完自动下一句"）
    private void OnRevealFinished()
    {
        if (onRevealDone != null)
        {
            var cb = onRevealDone;
            onRevealDone = null;   // 防止重复触发
            cb.Invoke();
            return;
        }
        RequestAdvance();
    }

    // 统一出口：确保同一句只触发一次 Advance
    private void RequestAdvance()
    {
        if (hasAdvanced) return;
        hasAdvanced = true;
        awaitingTapContinue = false;  // 自动续播已接管，退出"轻点待命"
        // ★ 句间停顿：这句话输出完后，先等待 lineDelay 秒，再输出下一句话
        if (advanceCoroutine != null) StopCoroutine(advanceCoroutine);
        advanceCoroutine = StartCoroutine(AdvanceAfterDelay());
    }

    // 一句话输出完后的"停顿"计时器：等 lineDelay 秒再触发下一句（可在 Inspector 自定义）
    private IEnumerator AdvanceAfterDelay()
    {
        yield return new WaitForSeconds(lineDelay);
        advanceCoroutine = null;
        pendingContinue?.Invoke();   // = DialogueMachine.Advance
    }

    // 内部加载时间计时器：等价于"这句原本剩余的打字时长"
    private IEnumerator BufferCoroutine(float duration)
    {
        isBuffering = true;
        yield return new WaitForSeconds(duration);
        isBuffering = false;
        OnRevealFinished();   // 内部加载时间自然走完 → 出选项 / 自动下一句
    }

    public override void ShowContinue(Action onContinue)
    {
        pendingContinue = onContinue;
        acceptTap = true;   // 允许"轻点任意处 = 继续"
        awaitingTapContinue = true;   // ★ 进入"轻点即继续"待命态（修复骰子定格后卡死的关键）
        // 不再依赖全屏遮罩按钮：遮罩设为不拦截，鼠标拖动可穿透到 ScrollRect
        if (continueOverlay != null) continueOverlay.gameObject.SetActive(false);
    }

    // ★ 骰子检定展示：由对话 UI 调用底层工具 Cd/SystemTools/DiceRoller 掷骰，
    //   先播放"快速翻面"的投掷动画（默认 2 秒），再定格到真实点数；不显示文字结果，
    //   动画结束后才允许玩家轻点继续 → 回报成败。分流由 DialogueMachine 决定。
    //   图片呈现只存在于对话框，不进底层骰子系统 DiceRoller。
    public override void ShowCheck(string diceExpr, int adjust, int dc, System.Action<bool> onResolved)
    {
        var result = DiceRoller.Roll(diceExpr);          // ★ 调用底层骰子工具
        int finalTotal = result.total + adjust;
        bool success = finalTotal >= dc;                 // 总点数(含调整) ≥ DC 即成功

        // 没配图 → 退回文本兜底，避免空引用
        if (diceFaceSprites == null || diceFaceSprites.Length < 6)
        {
            ShowLine("", "? 检定 " + diceExpr + " → [" + string.Join("][", result.rolls) + "] = " + result.total
                + "，DC " + dc + "：" + (success ? "成功！" : "失败。"));
            ShowContinue(() => onResolved?.Invoke(success));
            return;
        }

        acceptTap = false;   // 投掷动画期间不响应轻点，避免误触
        // 建一排骰子图片 → 立即开始"投掷翻面"动画 → 动画结束后才允许轻点继续
        var diceImages = CreateDiceRow(result.rolls.Length);
        if (diceRollCoroutine != null) StopCoroutine(diceRollCoroutine);
        diceRollCoroutine = StartCoroutine(RollDiceAnimation(diceImages, result.rolls, () =>
        {
            ShowContinue(() => onResolved?.Invoke(success));   // 看完轻点 → 回报成败
        }));
    }

    // 在对话流里建一排骰子图片（多颗横向、带间距），返回每颗骰子的 Image 引用
    private System.Collections.Generic.List<UnityEngine.UI.Image> CreateDiceRow(int count)
    {
        var images = new System.Collections.Generic.List<UnityEngine.UI.Image>(count);

        // 容器：横向排列，骰子间留 diceSpacing 间隔，整体居中
        var row = new GameObject("DiceRow", typeof(RectTransform));
        row.transform.SetParent(contentRoot, false);
        var hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = diceSpacing;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        // 让外层竖向布局组给它一个固定高度（= 单颗骰子大小），并横向占满以便居中
        var le = row.AddComponent<LayoutElement>();
        le.minHeight = diceSize;
        le.preferredHeight = diceSize;
        le.flexibleWidth = 1f;

        for (int i = 0; i < count; i++)
        {
            var die = new GameObject("Die" + i, typeof(UnityEngine.UI.Image));
            die.transform.SetParent(row.transform, false);
            var img = die.GetComponent<UnityEngine.UI.Image>();
            img.sprite = diceFaceSprites[0];     // 初始随便给一张，动画会快速覆盖
            img.preserveAspect = true;           // 图不是正方形也不会被拉变形
            img.raycastTarget = false;           // 不挡鼠标拖动 / 轻点续播
            var rt = die.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(diceSize, diceSize);
            images.Add(img);
        }
        RebuildAndScroll();
        return images;
    }

    // 投掷动画：在 diceRollDuration 秒内，每颗骰子每隔 diceFlipInterval 随机翻一次面，
    // 营造"正在掷骰"的感觉；时间到后定格到真实掷出的点数，再回调 onDone。
    private IEnumerator RollDiceAnimation(
        System.Collections.Generic.List<UnityEngine.UI.Image> diceImages,
        int[] finalRolls,
        System.Action onDone)
    {
        float t = 0f;
        float acc = 0f;
        while (t < diceRollDuration)
        {
            t += Time.deltaTime;
            acc += Time.deltaTime;
            if (acc >= diceFlipInterval)
            {
                acc = 0f;
                foreach (var img in diceImages)
                    img.sprite = diceFaceSprites[UnityEngine.Random.Range(0, 6)];   // 随机翻面
            }
            yield return null;
        }
        // 定格到真实结果
        for (int i = 0; i < diceImages.Count; i++)
        {
            int idx = Mathf.Clamp(finalRolls[i] - 1, 0, diceFaceSprites.Length - 1);   // 点数1→索引0
            diceImages[i].sprite = diceFaceSprites[idx];
        }
        diceRollCoroutine = null;
        onDone?.Invoke();
    }

    // 轻点（非拖动）屏幕任意处 → 续播逻辑：单击下一句 / 强制显示 / 跳过内部加载时间
    private void OnContinueTapped()
    {
        if (!acceptTap) return;
        if (isTyping)
        {
            // 情况A：这句话没说完 → 强制加载完，但进入"内部加载时间"才能下一句
            if (typingCoroutine != null) StopCoroutine(typingCoroutine);
            currentLineText.text = currentFullText;
            currentLineCG.alpha = 1;
            isTyping = false;
            int shown = currentLineText.text.Length;
            // 内部加载时间 = 这句话"尚未显示部分"应花的打字时间
            // （让整句总占用 ≈ 原打字时长）。若想改成"整句时长不论已显示多少"，
            //   把下面一行换成：float dur = currentFullText.Length * typingSpeed;
            float dur = Mathf.Max(0f, (currentFullText.Length - shown)) * typingSpeed;
            if (bufferCoroutine != null) StopCoroutine(bufferCoroutine);
            bufferCoroutine = StartCoroutine(BufferCoroutine(dur));
            RebuildAndScroll();
        }
        else if (isBuffering)
        {
            // 情况B：内部加载时间中再次轻点 → 结束计时，立即出选项 / 下一句
            if (bufferCoroutine != null) StopCoroutine(bufferCoroutine);
            isBuffering = false;
            OnRevealFinished();
        }
        else
        {
            // 情况C：正常待续播态（例如骰子翻面定格后）→ 轻点任意处即继续
            if (awaitingTapContinue && pendingContinue != null)
            {
                awaitingTapContinue = false;   // 消费一次，防止重复触发
                pendingContinue.Invoke();
            }
        }
    }

    public override void ShowChoices(List<ChoiceData> choices, Action<ChoiceData> onPick)
    {
        pendingContinue = null;   // ★ 清掉上一节点残留的 Advance 回调
        awaitingTapContinue = false;   // 选项阶段不响应"轻点继续"
        continueOverlay.gameObject.SetActive(false);

        // 先把选项缓存起来，等"这一行台词彻底打完"之后再生成按钮
        pendingChoices = choices;
        pendingOnPick = onPick;

        if (isTyping || isBuffering)
        {
            // 台词还在打字 / 内部加载中 → 等打完再出按钮
            acceptTap = true;                // 允许轻点快速跳过打字，跳过后立刻出选项
            onRevealDone = SpawnChoicesNow;
        }
        else
        {
            // 极少情况：台词已经显示完了，直接出按钮
            SpawnChoicesNow();
        }
    }

    // 真正生成选项按钮（只在台词播完之后调用，解决"按钮出现过早"）
    private void SpawnChoicesNow()
    {
        acceptTap = false;      // ★ 选项出现后，停止响应"轻点继续"
        hasAdvanced = true;     // 防呆：选项展示阶段不再触发任何自动 Advance
        onRevealDone = null;

        foreach (var c in pendingChoices)
        {
            var choice = c;   // 复制一份，避免 foreach 闭包捕获到最后一个选项

            // ★ 是否消耗（once）：已经消耗过的选项直接跳过，不再生成按钮
            if (choice.once && StoryFlags.Get("used_" + choice.id))
                continue;

            var btn = Instantiate(choiceButtonPrefab, contentRoot);
            ConfigureChoiceLayout(btn);   // ★ 归一化按钮布局，避免叠在一起

            // 记忆效果：用 StoryFlags 查"这个选项之前被选过没"（key = chosen_选项id）
            bool alreadyChosen = StoryFlags.Get("chosen_" + choice.id);

            var tmp = btn.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null)
            {
                tmp.text = choice.text;
                // 记忆效果：选过的变灰来区分；没选过是白色
                tmp.color = alreadyChosen ? new Color(0.6f, 0.6f, 0.6f, 1f) : Color.white;
            }

            var img = btn.GetComponent<Image>();
            if (img != null)
            {
                img.enabled = true;
                // 背景始终透明：灰色只体现在"文字"上，按钮本身不染色
                img.color = new Color(1f, 1f, 1f, 0f);
            }

            // 单击时先记下"已选过"，下次这个菜单再出现就会变灰，然后才走正常跳转
            btn.GetComponent<Button>().onClick.AddListener(() =>
            {
                StoryFlags.Set("chosen_" + choice.id, true);   // 记忆变灰（原逻辑保留）
                if (choice.once)
                    StoryFlags.Set("used_" + choice.id, true);  // ★ 消耗：标记已用，下次不再出现
                pendingOnPick?.Invoke(choice);
            });
        }
        RebuildAndScroll();
    }

    // 让选项按钮以"顶对齐拉伸 + 固定行高"进入垂直布局组，与对话行一致，避免重叠
    private void ConfigureChoiceLayout(GameObject btn)
    {
        var rt = btn.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0, 1);
        rt.anchorMax = new Vector2(1, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(0, 0);   // 宽高交给父级 VerticalLayoutGroup 控制

        var le = btn.GetComponent<LayoutElement>();
        if (le == null) le = btn.AddComponent<LayoutElement>();
        le.minHeight = 44;
        le.preferredHeight = 44;
        le.flexibleWidth = -1;

        // 按钮内文字归位 + 可换行 + 居中
        var tmp = btn.GetComponentInChildren<TextMeshProUGUI>();
        if (tmp != null)
        {
            var tRT = tmp.GetComponent<RectTransform>();
            tRT.anchorMin = new Vector2(0, 0);
            tRT.anchorMax = new Vector2(1, 1);
            tRT.anchoredPosition = Vector2.zero;
            tRT.sizeDelta = Vector2.zero;
            tmp.enableWordWrapping = true;
            tmp.alignment = TextAlignmentOptions.Center;
        }
    }

    public override void Hide()
    {
        continueOverlay.gameObject.SetActive(false);
        acceptTap = false;
        if (typingCoroutine != null) StopCoroutine(typingCoroutine);
        if (bufferCoroutine != null) StopCoroutine(bufferCoroutine);
        if (diceRollCoroutine != null) StopCoroutine(diceRollCoroutine);
        if (advanceCoroutine != null) StopCoroutine(advanceCoroutine);
        isTyping = false;
        isBuffering = false;
        hasAdvanced = true;   // 防止 Hide 之后再被 tick 触发 Advance
        awaitingTapContinue = false;
        onRevealDone = null;
        pendingChoices = null;
        pendingOnPick = null;
    }

    // 挂在 ScrollRect 上的"轻点转发器"：
    // 只有"按下到松开几乎没移动"才算轻点 → 续播；一旦拖动就交给 ScrollRect 滚动，互不冲突。
    private class DialogueTapForwarder : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public System.Action onTap;
        public float tapThreshold = 8f;   // 移动超过这个像素数就视为拖动，不触发续播
        private Vector2 downPos;
        private bool downValid = false;

        public void OnPointerDown(PointerEventData e)
        {
            downPos = e.position;
            downValid = true;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (!downValid) return;
            downValid = false;
            if (Vector2.Distance(downPos, e.position) <= tapThreshold)
                onTap?.Invoke();
        }
    }
}
