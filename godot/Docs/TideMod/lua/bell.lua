-- Only declared variables survive a save. Each event receives a fresh VM.
drl.var("tolls", 0)
drl.define("echo", "set_flag|bell_echo")

drl.define("tower", "set_quest|quest_belfry")
drl.on("onStoryNode", function(ctx)
    if ctx.storyKey == "story_forest" and ctx.nodeKey == "tower" then drl.run("tower") end
end)

-- Original named callbacks receive the JSON string first, then the table.
function hear(json, ctx)
    if ctx.templateKey == "bell_keeper" then
        drl.set("tolls", ctx.vars.tolls + 1)
        if ctx.phase == 2 then drl.energy(10) end
    end
end
registerHook("onBossPhase", "hear")

function onBossTurn(ctx)
    if ctx.templateKey ~= "bell_keeper" then return end
    if ctx.phase == 1 then
        if ctx.phaseTurn == 1 and ctx.flags.bell_promise then
            drl.intent("echo")
            drl.run("echo")
        else
            drl.intent("clapper")
        end
    elseif ctx.phase == 2 and ctx.intent == "call" and ctx.reinforcements == 0 then
        drl.intent("wave")
    end
end

drl.on("onBattleEnd", function(ctx)
    if ctx.templateKey == "bell_keeper" then
        drl.run("finish")
        if ctx.outcome == "Victory" then drl.gold(ctx.vars.tolls) end
    end
end)
drl.define("finish", "clear_quest|quest_belfry")
