using UnityEngine;
using System.Collections.Generic;
/// <summary>
/// 这个文件是用来存储对话中使用的全局变量的，类似于游戏中的flag系统
/// </summary>
public static class StoryFlags
{
    private static Dictionary<string, bool> flags = new Dictionary<string, bool>();

    public static bool Get(string key) =>flags.TryGetValue(key,out bool v)? v : false;

    public static void Set(string key, bool value) => flags[key] = value;

}