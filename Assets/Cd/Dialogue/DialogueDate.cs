using UnityEngine;
using System.Collections.Generic;
using System;

// 1. 选项
[Serializable]
public class ChoiceData
{
    public string id;
    public string text;
    public string next;
    public string variable;
    public bool variableValue = true;
    public bool once;
}

// 2. 分支
[Serializable]
public class BranchData
{
    public string condition;     // ★ 修：原来是 condtion
    public string next;
}

// 3. 节点（关键：就是这一个类！）
[Serializable]
public class DialogueDate
{
    public string speaker;                  // ★ 补
    public string text;                     // ★ 补
    public string next;                     // ★ 补
    public List<ChoiceData> choices;        // ★ 补
    public List<BranchData> branch;         // ★ 补
    public bool end;                        // ★ 补

    // ★ 新增：骰子检定字段（从对话表读取，供后续判定逻辑使用）
    public string controlVar;               // 控制变量（暂未使用）
    public string dice;                     // 骰子公式，如 "2d6"；空字符串=非检定节点
    public bool isCheck;                    // 是否鉴定节点
    public int adjust;                      // 调整值
    public int dc;                          // 难度阈值 DC
    public string successNext;              // 检定成功跳转
    public string failNext;                 // 检定失败跳转
}

// 4. 节点 entry
[Serializable]
public class NodeEntry
{
    public string id;
    public DialogueDate node;               // ★ 用 DialogueNode，不是 DialogueData
}

// 5. 顶层数据
[Serializable]
public class DialogueData
{
    public string start;
    public List<NodeEntry> nodes;
}
