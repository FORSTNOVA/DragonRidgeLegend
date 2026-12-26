using System;
using System.Collections.Generic;
using System.Linq;

namespace DragonRidge;

public record SavedObjective(string Name,string? Brief);
public record QuestPage(string Name,string Brief,string Source,string State,bool Active,int Next);

public sealed partial class Adventure
{
    private int LatestLead => Data.Extra.Leads.Keys.Where(k=>k>0 && k<=S.Level).DefaultIfEmpty(0).Max();
    private bool TrackingStoryQuest(int lead) => P.Story.Quest.Length>0 && (Data.CustomMain || P.Story.AssignedAt>=lead);

    public QuestPage[] QuestPages()
    {
        if (Data.CustomMain)
        {
            string goalKey=P.Story.Quest;
            if (P.Endings.Count>0 || goalKey=="")
                return [new(Data.CampaignTitle,Guide,"主线剧情",P.Endings.Count>0 ? "已达成" : "任务提示",true,-1)];
            // Only follow this campaign's active chain, validated by LinkQuests.
            var quests=Map.Quests.Concat(Data.Extra.Requests).ToDictionary(q=>q.Key);
            var chain=new List<QuestPage>();
            while (true)
            {
                var quest=quests[goalKey];
                bool active=chain.Count==0;
                bool linked=Data.Extra.Links.TryGetValue(goalKey,out string? nextId);
                chain.Add(new(quest.Name,quest.Brief,Data.CampaignTitle,active ? "剧情指引" : "任务提示",
                    active,linked ? chain.Count+1 : -1));
                if (!linked) return chain.ToArray();
                goalKey=nextId!;
            }
        }
        var tasks = Map.Quests.Concat(Data.Extra.Requests).ToArray();
        var indices = tasks.Select((q,i) => (q.Key,i)).ToDictionary(t => t.Key,t => t.i);
        var leads = Data.Extra.Leads;
        int level = LatestLead;
        string goal;
        if (Flag("game_completed")) goal = leads.TryGetValue(0,out var ending) ? ending : "quest_game_completed";
        else if (TrackingStoryQuest(level)) goal=P.Story.Quest;
        else if (level != 0) goal = leads[level];
        else goal = S.Stage == Stage.Opening ? "quest_prologue" : "quest_forest_start";

        var result = new List<QuestPage>();
        foreach (var task in tasks)
        {
            bool milestone = indices[task.Key] < Map.Quests.Length;
            bool current = task.Key == goal;
            var at = leads.Where(pair => pair.Value == task.Key).Select(p=>p.Key).Order().ToArray();
            string source = current && P.Story.Quest==task.Key ? "剧情指引" : at.Length > 0 ? at[0] == 0 ? "结局后记" : $"第 {at[0]} 级 · 成长线索"
                : milestone ? "主线剧情" : "模组任务链";
            string state = milestone ? Reached(task) ? "已达成" : "未达成" : "任务提示";
            int next = Data.Extra.Links.TryGetValue(task.Key,out var follow) ? indices[follow] : -1;
            result.Add(new(task.Name,task.Brief,source,state,current,next));
        }
        if (S.Original?.Task is { } saved)
            result.Add(new(saved.Name,saved.Brief is string description ? description : "原存档未附任务说明。","原版存档 · 导入时的目标","历史记录",false,-1));
        return result.ToArray();
    }

    public int CurrentQuest => Array.FindIndex(QuestPages(),p=>p.Active);
}
