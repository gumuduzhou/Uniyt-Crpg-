using System;                          // ★ 之前漏了，这次保留
using UnityEngine;
using System.Collections.Generic;

// =========================================================
// 1. 让 JsonUtility 支持"数组根 json"
// =========================================================
public static class JsonHelper
{
    [Serializable]
    private class Wrapper<T> { public T[] items; }

    public static T[] FromJsonArray<T>(string json)
    {
        // 把 [ {...}, {...} ] 包成 { "items":[...]}，骗过 JsonUtility
        string wrapped = "{\"items\":" + json + "}";
        Wrapper<T> w = JsonUtility.FromJson<Wrapper<T>>(wrapped);
        return w.items;
    }
}

// =========================================================
// 2. 对话表行（字段名直接用中文，对应你的 json 键）
// =========================================================
[Serializable]
public class DialogueTableRow
{
    public string id;
    public string 说话人;
    public string 台词;
    public string 下一节点;
    public string 分支条件;
    public string 分支跳到;
    public string 控制变量;     // 控制变量（暂未使用，先读进来）
    public string 骰子;         // 骰子公式，如 "2d6"；空字符串=非检定节点
    public string 是否鉴定;     // "是" / "" —— 是否为骰子检定节点
    public string 调整值;       // 检定加值（数字字符串，如 "1"）
    public string DC;           // 难度阈值（数字字符串，如 "6"）
    public string 成功跳转;     // 检定成功要跳转的节点 id
    public string 失败跳转;     // 检定失败要跳转的节点 id
    public string 是否结束;     // 你的 json 里是 "是" / "" / "否"
}

// =========================================================
// 3. 选项表行
// =========================================================
[Serializable]
public class ChoiceTableRow
{
    public string id;
    public string 节点id;
    public string 选项id;
    public string 选项文字;
    public string 跳到节点;
    public string 变量;       // 没设就空字符串
    public string 变量值;     // 你的 json 里是 "" / "true" / "false"
    public string 是否消耗;   // "是" / "" —— 选过一次后是否从选项中移除（一次性选项）
}

// =========================================================
// 4. 控制器（持有两个 TextAsset + 运行时合并）
// =========================================================
public class DialogueController : MonoBehaviour
{
    public TextAsset dialogueTableAsset;   // 拖 序章玩家对话表.json
    public TextAsset choiceTableAsset;     // 拖 序章玩家选项表.json
    public DialogueUI ui;                  // 可留空
    public string startNodeId = "wake";    // 开场节点 id

    public DialogueData GetData() => Merge();

    private DialogueData Merge()
    {
        // ★ 用 JsonHelper 解析裸数组根
        var dlg = JsonHelper.FromJsonArray<DialogueTableRow>(dialogueTableAsset.text);
        var chc = JsonHelper.FromJsonArray<ChoiceTableRow>(choiceTableAsset.text);

        var nodes = new List<NodeEntry>();
        var map = new Dictionary<string, DialogueDate>();

        foreach (var r in dlg)
        {
            // 安全解析数字字段：空字符串或非法值 → 0
            int adjust = 0;
            int dc = 0;
            int.TryParse(r.调整值, out adjust);
            int.TryParse(r.DC, out dc);

            var node = new DialogueDate
            {
                speaker = r.说话人,
                text = r.台词,
                next = r.下一节点,
                end = (r.是否结束 == "是" || r.是否结束 == "true"), // 字符串→bool
                choices = new List<ChoiceData>(),
                branch = new List<BranchData>(),
                // ★ 新增：把骰子检定相关列读进节点
                controlVar = r.控制变量,
                dice = r.骰子,                                       // 如 "2d6"，空=非检定
                isCheck = (r.是否鉴定 == "是" || r.是否鉴定 == "true"),
                adjust = adjust,
                dc = dc,
                successNext = r.成功跳转,
                failNext = r.失败跳转
            };
            if (!string.IsNullOrEmpty(r.分支条件) && !string.IsNullOrEmpty(r.分支跳到))
                node.branch.Add(new BranchData { condition = r.分支条件, next = r.分支跳到 });

            nodes.Add(new NodeEntry { id = r.id, node = node });
            map[r.id] = node;
        }

        foreach (var c in chc)
        {
            if (!map.TryGetValue(c.节点id, out var target)) continue;

            // 变量值字符串 → bool
            bool varValue = (c.变量值 == "true" || c.变量值 == "是");

            target.choices.Add(new ChoiceData
            {
                id = c.选项id,
                text = c.选项文字,
                next = c.跳到节点,
                variable = string.IsNullOrEmpty(c.变量) ? null : c.变量,
                variableValue = varValue,
                once = (c.是否消耗 == "是" || c.是否消耗 == "true")   // ★ 新增：消耗型（一次性）选项
            });
        }

        return new DialogueData
        {
            start = string.IsNullOrEmpty(startNodeId) ? dlg[0].id : startNodeId,
            nodes = nodes
        };
    }
}
