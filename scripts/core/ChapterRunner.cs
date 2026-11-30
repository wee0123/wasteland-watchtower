using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Shouwang;

/// <summary>
/// 章节节点图执行器：只管流程与状态，不碰 UI。
/// 六种节点：start / event / dialogue / decision / butterfly / location / ending。
/// </summary>
public class ChapterRunner
{
    public ChapterData Chapter { get; }
    public Flags Flags { get; }
    public Inventory Inventory { get; }
    public NodeDef? Current { get; private set; }
    public NodeDef? CurrentLocation { get; private set; }
    public bool Finished { get; private set; }

    public Action<NodeDef, List<string>>? OnText;
    public Action<NodeDef, List<LineDef>>? OnDialogue;
    public Action<NodeDef, List<OptionEntry>>? OnOptions;
    public Action<NodeDef>? OnEnterLocation;
    public Action<NodeDef, string>? OnEnding;
    public Action<string>? OnCheckpoint;
    /// <summary>获得物品（用于屏幕中央的提示条）。</summary>
    public Action<string, int>? OnItemGained;

    private string _pendingNext = "";
    private NodeDef? _pendingLocation;
    private readonly HashSet<string> _visitedLocations = new();

    public ChapterRunner(ChapterData chapter, Flags flags, Inventory inventory)
    {
        Chapter = chapter;
        Flags = flags;
        Inventory = inventory;
    }

    public void Start()
    {
        Finished = false;
        EnterNode(Chapter.Start);
    }

    /// <summary>直接跳节点（调试用）。</summary>
    public void EnterNode(string id)
    {
        if (Finished) return;

        NodeDef? node = Chapter.Get(id);
        if (node == null)
        {
            GD.PushError($"[Runner] 节点不存在：{id}");
            return;
        }

        Current = node;
        if (!string.IsNullOrEmpty(node.Checkpoint)) OnCheckpoint?.Invoke(node.Checkpoint);

        // 任何节点都可以带 write（事件节点的效果写在节点上，蝴蝶效应同理）
        if (node.Write.Count > 0) Flags.ApplyPatch(node.Write);
        ApplyItems(node.Give, node.Take);

        switch (node.Type)
        {
            case "start":
                GoNext(node);
                break;

            case "event":
            case "butterfly":
                ShowOrSkip(node, node.Content);
                break;

            case "dialogue":
                if (node.Lines.Count > 0)
                {
                    _pendingNext = node.Next;
                    OnDialogue?.Invoke(node, node.Lines);
                }
                else GoNext(node);
                break;

            case "decision":
                List<OptionEntry> entries = OptionsFor(node);
                List<OptionEntry> usable = entries.Where(e => e.Enabled).ToList();
                if (usable.Count == 0)
                {
                    GD.PushError($"[Runner] 决策节点 {node.Id} 没有可用选项");
                    return;
                }
                // 过滤掉隐藏判定后只剩一个可用选项 → 直接落定，不打扰玩家
                if (entries.Count == 1 && usable.Count == 1)
                {
                    Choose(usable[0].Option.Id);
                    return;
                }
                OnOptions?.Invoke(node, entries);
                break;

            case "location":
                CurrentLocation = node;
                if (node.EnterContent.Count > 0 && _visitedLocations.Add(node.Id))
                {
                    _pendingLocation = node;
                    OnText?.Invoke(node, node.EnterContent);
                }
                else
                {
                    OnEnterLocation?.Invoke(node);
                }
                break;

            case "ending":
                Finished = true;
                OnEnding?.Invoke(node, node.Ending);
                break;

            default:
                GD.PushError($"[Runner] 未知节点类型 {node.Type}（{node.Id}）");
                break;
        }
    }

    private void ShowOrSkip(NodeDef node, List<string> content)
    {
        if (content.Count > 0)
        {
            _pendingNext = node.Next;
            OnText?.Invoke(node, content);
        }
        else
        {
            GoNext(node);
        }
    }

    private void GoNext(NodeDef node)
    {
        if (!string.IsNullOrEmpty(node.Next)) EnterNode(node.Next);
    }

    /// <summary>文本 / 对话播放结束后由 UI 调用。</summary>
    public void Continue()
    {
        if (_pendingLocation != null)
        {
            NodeDef loc = _pendingLocation;
            _pendingLocation = null;
            _pendingNext = "";
            OnEnterLocation?.Invoke(loc);
            return;
        }

        string next = _pendingNext;
        _pendingNext = "";
        if (!string.IsNullOrEmpty(next)) EnterNode(next);
    }

    /// <summary>取消当前节点的推进，退回当前场景继续探索（二次确认取消时用）。</summary>
    public void AbortToLocation()
    {
        _pendingNext = "";
        _pendingLocation = null;
        if (CurrentLocation != null) OnEnterLocation?.Invoke(CurrentLocation);
    }

    /// <summary>节点/选项上的给物与取物。同一个 id 写多次就是多件。</summary>
    private void ApplyItems(List<string> give, List<string> take)
    {
        if (give != null)
            foreach (string id in give)
            {
                Inventory.Add(id);
                OnItemGained?.Invoke(id, 1);
            }
        if (take != null)
            foreach (string id in take) Inventory.Remove(id);
    }

    public List<OptionDef> AvailableOptions(NodeDef node)
        => node.Options.Where(o => FlagCondition.Evaluate(o.Condition, Flags, Inventory)).ToList();

    /// <summary>选项 + 是否可选 + 不可选的原因（缺物品时置灰用）。</summary>
    public List<OptionEntry> OptionsFor(NodeDef node)
    {
        var list = new List<OptionEntry>();
        foreach (OptionDef o in node.Options)
        {
            bool ok = FlagCondition.Evaluate(o.Condition, Flags, Inventory);
            if (!ok && o.HideWhenUnmet) continue;   // 隐藏判定：不出现

            string reason = "";
            if (!ok)
            {
                List<string> missing = FlagCondition.MissingItems(o.Condition, Flags, Inventory);
                reason = missing.Count > 0 ? "缺少 " + string.Join("、", missing) : "条件未满足";
            }
            list.Add(new OptionEntry { Option = o, Enabled = ok, Reason = reason });
        }
        return list;
    }

    public void Choose(string optionId)
    {
        NodeDef? node = Current;
        if (node == null) return;
        OptionDef? opt = node.Options.FirstOrDefault(o => o.Id == optionId);
        if (opt == null)
        {
            GD.PushError($"[Runner] 选项不存在：{optionId}");
            return;
        }

        // 文档要求：先写状态，再播蝴蝶效应，最后跳转。不允许先跳后写。
        Flags.ApplyPatch(opt.Write);
        ApplyItems(opt.Give, opt.Take);

        if (!string.IsNullOrEmpty(opt.Target)) EnterNode(opt.Target);
        else GoNext(node);
    }

    /// <summary>玩家在场景里与物件交互。</summary>
    public bool Interact(InteractableDef it)
    {
        if (it.Once && !string.IsNullOrEmpty(it.SetFlag) && Flags.GetBool(it.SetFlag))
            return false;
        if (!FlagCondition.Evaluate(it.Condition, Flags, Inventory))
            return false;

        if (!string.IsNullOrEmpty(it.SetFlag)) Flags.SetBool(it.SetFlag, true);
        EnterNode(it.Target);
        return true;
    }

    /// <summary>当前位置下当前可交互的物件（按条件过滤）。</summary>
    public List<InteractableDef> ActiveInteractables()
    {
        if (CurrentLocation == null) return new List<InteractableDef>();
        return CurrentLocation.Interactables
            .Where(it => FlagCondition.Evaluate(it.Condition, Flags, Inventory))
            .Where(it => !(it.Once && !string.IsNullOrEmpty(it.SetFlag) && Flags.GetBool(it.SetFlag)))
            .ToList();
    }
}
