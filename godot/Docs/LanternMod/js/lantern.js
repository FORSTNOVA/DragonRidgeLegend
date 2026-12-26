// Star Lantern. The game stores numbers. The worker owns the Lens and page.
const ui = require("electron");
const optics = require("optics");
drl.var("welcome", 0);
drl.var("charge", 0);

function lens() {
    if (!optics.$has("prism")) optics.$keep("prism", new optics.Lens());
    return optics.$get("prism");
}

async function display(phase, round, energy, gold) {
    if (ui.$has("lamp") && ui.$get("lamp").isDestroyed()) ui.$release(ui.$get("lamp"));
    if (!ui.$has("lamp")) {
        const panel = new ui.BrowserWindow({
            width:460, height:560, minWidth:380, minHeight:490, show:false
        });
        await panel.loadFile("lantern.html");
        // Start at the right edge. Subsequent turns respect the player's position.
        const [left, top, width, height] = await panel.webContents.executeJavaScript(
            "[screen.availLeft, screen.availTop, screen.availWidth, screen.availHeight]");
        const [w, h] = panel.getSize();
        panel.setPosition(left + Math.max(0, width - w - 12), top + Math.max(0, Math.floor((height - h) / 2)));
        ui.$keep("lamp", panel);
    }
    const panel = ui.$get("lamp");
    const state = JSON.stringify({phase, round, energy, gold});
    await panel.webContents.executeJavaScript("window.lantern.update(" + state + ")");
    if (!panel.isVisible()) panel.show();
}

function onGameStart(ctx) {
    if (ctx.preview) return;
    optics.charge(4, async (err, coins) => {
        if (err) throw err;
        drl.gold(coins);
        drl.set("welcome", coins);
        lens().record(0);
        await display(0, 0, 0, coins);
    });
}

async function onBossPhase(ctx) {
    if (ctx.preview) return;
    const amount = await optics.$async.charge(ctx.phase);
    lens().record(amount);
    drl.energy(amount);
    drl.set("charge", amount);
    await display(ctx.phase, ctx.round, amount, ctx.vars.welcome);
}

async function onBossTurn(ctx) {
    if (ctx.preview) return;
    const prism = lens();
    // A save can be resumed with a new host or with another slot's old reading.
    if (prism.read() !== ctx.vars.charge) prism.record(ctx.vars.charge);
    await display(ctx.phase, ctx.round, optics.readLens(prism), ctx.vars.welcome);
}
