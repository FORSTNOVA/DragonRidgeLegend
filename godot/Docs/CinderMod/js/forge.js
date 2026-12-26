// The campaign persists declared variables, including between boss phases.
drl.var("phases", 0);
drl.var("decisions", 0);
drl.define("remember", "set_flag|sentry_remembers");

drl.on("onStoryNode", c => {
    if (c.nodeKey === "oath") drl.run("remember");
});

module.exports = {
    onBossPhase(c) {
        drl.set("phases", c.vars.phases + 1);
        if (c.phase === 2) drl.energy(10);
    },
    onBossTurn(c) {
        drl.set("decisions", c.vars.decisions + 1);
        if (c.mechanic === "netharion" && c.phase === 1 && c.phaseTurn === 1)
            drl.intent("breath");
        if (c.templateKey === "ember_core" && c.phase === 2 && c.phaseTurn === 1)
            drl.intent("pause");
    },
    onBattleEnd(c) {
        if (c.outcome === "Victory") drl.gold(c.vars.phases * 2);
    }
};
