// Runtime combat values come from the same source rows as the mod bindings.
module.exports = ({d, text, parameters}) => {
    const skills = d("SkillConfig"), effects = d("SkillEffects");
    const active = {
        Skill:"power_strike", Wheel:"whirlwind", Cry:"battle_cry", Counter:"last_stand", Break:"armor_break",
        Legend:"legend_strike", Awaken:"dragon_awakening", Vital:"vital_strike", Rally:"pre_battle_rally"
    };
    const fields = {
        damage:["damageMultiplier"], damage_with_debuff:["damageMultiplier","debuffDuration"],
        buff_with_heal:["buffMultiplier","buffDuration","healPercent"],
        conditional_damage:["hpThresholdPercent","damageMultiplier"],
        armor_break:["defReducePercent","defReduceDuration","damageMultiplier"],
        dragon_awakening:["atkBuff","defBuff","cdAccel","duration"],
        vital_strike:["damageMultiplier","executeMultiplier","executeThreshold"],
        rally:["damageMultiplier","rallyStacks"], legend_strike:["damageMultiplier","ignoreDefPercent"]
    };
    const step = skill => {
        const effect = effects[skill.effectKey];
        const values = {};
        for(const field of fields[effect.type]) {
            if(!Number.isFinite(+effect[field])) throw Error(skill.key+" / "+field);
            values[field] = +effect[field];
        }
        return {Key:skill.key,Name:text(skill.nameKey),Level:+skill.unlockLevel,Cooldown:+skill.cooldown,Values:values};
    };
    const moves = {};
    for(const [move, key] of Object.entries(active)) {
        const skill = skills["skill_"+key];
        moves[move] = [step(skill)];
        if(Object.hasOwn(skill,"upgradeKey")) {
            const next=skills[skill.upgradeKey];
            if(next.replaces!==skill.key || +next.unlockLevel!==skill.upgradeLevel)throw Error("Skill ladder: "+key);
            moves[move].push(step(next));
        }
    }
    const params = ["energyMax","energyGainOnHitRatio","energyGainOnHitMax","critChanceBase","critMultiplier",
        "dodgeBaseChance","fleeBaseChance","fleePerLevelBonus","dropGoldMultiplier","comboCritBonusPerCombo",
        "comboMaxLevel","enemyCritMultiplier","enemyCritChanceBase","playerPoisonDmgPercent","enemyBleedDmgPercent"];
    const tuning=Object.fromEntries(params.map(key=>[key[0].toUpperCase()+key.slice(1),parameters[key]]));
    const clips = {};
    const source = d("SkillCinematicConfig");
    for(const [key,r] of Object.entries(source)){
        if(key==="_comment")continue;
        const [move]=Object.entries(active).find(([,stem])=>"skill_"+stem===key);
        const flash = /^rgba\((\d+),(\d+),(\d+),([.0-9]+)\)$/.exec(r.flash);
        if(!flash || !/^skill_[a-z0-9_]+\.mp4$/.test(r.file))throw Error("Unsupported skill clip "+key);
        const color=flash.slice(1,4).map(channel=>(+channel).toString(16).padStart(2,"0")).join("");
        clips[move]={Key:key,Color:color,Opacity:+flash[4],Flash:r.flashDuration,Shake:r.shake,Freeze:r.freeze};
    }
    return {Skills:moves,Tuning:tuning,Cinematics:clips};
};
