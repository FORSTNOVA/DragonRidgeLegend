// Only costs and rewards consumed by native activities are adjustable.
// Validate each source shape, including which attributes an activity may grant.
module.exports = ({d,text}) => {
    const config = d("ActivityConfig");
    const tasks = {
        combat:["study_combat","STR CON","courseScore"], magic:["study_magic","INT WIL","courseScore"],
        smith:["work_blacksmith","STR","gold mood"], work:["work_inn","CHA","gold mood"],
        inn:["rest_inn","","mood hp"], home:["rest_home","","mood"],
        books:["read_book","INT AGI","mood"], strength:["train_str","STR",""],
        meditate:["meditate","WIL AGI","mood"]
    };
    const jobs = {};
    for (const [key,[name,attributes,extras]] of Object.entries(tasks)) {
        const Id = "act_"+name, task=config[Id], rewards=task.rewards;
        const fields = ["fatigue"];
        if (attributes) fields.push("stats");
        if (extras) fields.push(...extras.split(" "));
        if (fields.sort().join()!==Object.keys(rewards).sort().join() || (key==="inn" && rewards.hp!=="full"))
            throw Error("Activity reward changed: "+Id);
        const Stats={};
        if (attributes) {
            if(Object.keys(rewards.stats).join(" ")!==attributes)throw Error("Activity attributes changed: "+Id);
            for(const [field,amount] of Object.entries(rewards.stats))Stats[field]=Number(amount);
        }
        jobs[key]={Id,Name:task.name,Cost:+task.costAP,Gold:key==="inn" ? +task.costGold : 0,Stats,Fatigue:+rewards.fatigue,
            Mood:fields.includes("mood") ? +rewards.mood : 0,
            Income:fields.includes("gold") ? +rewards.gold : 0,
            Score:fields.includes("courseScore") ? +rewards.courseScore : 0};
    }
    const store=d("ShopConfig").shop_blacksmith;
    const room=d("InnConfig").inn_boar_rest;
    const potion=d("ConsumableConfig").consumable_potion;
    if (store.consumablePool!=="consumable_potion" || room.restoreType!=="full")
        throw Error("Unexpected potion stock or overnight recovery rule.");
    const cfg=d("FatigueMoodConfig");
    const bands = group => Object.values(group).map(t=>({Min:t.min,Max:t.max,Label:t.label,Rate:t.eff}));
    return {Jobs:jobs,Fatigue:bands(cfg.fatigueTiers),Mood:bands(cfg.moodTiers),
        FatigueDecay:cfg.weeklyDecay.fatigueDecay, MoodRegression:cfg.weeklyDecay.moodRegression,
        Neutral:cfg.weeklyDecay.moodNeutral, Merchant:text(store.nameKey), Greeting:text(store.greetingKey),
        InnName:text(room.nameKey), PotionName:text(potion.nameKey), PotionDescription:text(potion.descKey),
        WeaponPool:store.weaponPool, ArmorPool:store.armorPool};
};
