// The source stores each pool as a JS literal with function bodies. Only import
// its text, weights and choice labels. The corresponding rules live in C#.
module.exports = function weekly(script,scenes) {
    const art = {
        elder_training:"Oath", hidden_chest:"Whisper", boar_ambush:"Whisper", villager_gift:"Ashford",
        strange_dream:"Dream", forest_song:"Whisper", hans_ore:"Mine", mysterious_traveler:"Wilds",
        shadow_surge:"Cavern", rainy_week:"Pass", oldethan_story:"Ashford", cecilia_song:"Boulder",
        market_discount:"Boulder", wandering_knight:"Road", forest_clearing:"Whisper",
        dark_temptation:"Dream", volcano_eruption:"Peak", villager_panic:"Ashford", mordred_dream:"Mordred",
        elena_warning:"Elena", merlin_scroll:"Academy", allens_letter:"Oath", silver_wing_sighting:"Silver"
    };
    const pool = {};
    for (const [,tier,group] of script.matchAll(/^  _tier(\d)Events\(\) \{([\s\S]+?)^  \}/gm)) {
        for (const [,key,weight,choice,title,body,details] of group.matchAll(
            /^      \{ key: '(\w+)', weight: (\d+),( needsChoice: true,)?\n        title: '([^']+)',\n        text: '([^']+)',([\s\S]*?)^      \}/gm)) {
            const options = Array.from(details.matchAll(/^          \{ text: '([^']+)'/gm),m=>m[1]);
            if (!Object.hasOwn(art,key) || Object.hasOwn(pool,key) || options.length !== (choice ? 2 : 0))
                throw Error("Check weekly event "+key);
            pool[key] = {Key:key, Tier:+tier, Weight:+weight, Options:options};
            const lines = [{Voice:"旁白",Body:body}];
            if (key === "allens_letter") {
                const [,intro,letter] = body.match(/^([^"]+)(".*")$/);
                lines[0].Body = intro;
                lines.push({Voice:"艾伦长老",Body:letter});
            }
            scenes["week_"+key] = {Title:title, Art:art[key], Lines:lines};
        }
    }
    if (Object.keys(pool).join() !== Object.keys(art).join()) throw Error("Unexpected set of weekly events.");
    return pool;
};
