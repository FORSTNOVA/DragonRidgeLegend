// Run in the ORIGINAL game's browser tab. Nothing is uploaded or changed.
// Then call e.g. await exportDragonRidgeSave("indexedDB", 1).
async function exportDragonRidgeSave(store, slot) {
    if (!Number.isInteger(slot) || slot < 0 || slot > 4)
        throw new Error("请选择 0 到 4 号存档。");
    let record, awards;
    if (store === "indexedDB") {
        const db = await new Promise((resolve, reject) => {
            const open = indexedDB.open("dragon_ridge_legend");
            open.onupgradeneeded = () => {
                open.transaction.abort(); // Never create a missing database.
                reject(new Error("当前网站没有原版存档库。"));
            };
            open.onerror = () => reject(open.error);
            open.onsuccess = () => resolve(open.result);
        });
        try {
            const tx = db.transaction(["saves", "globals"], "readonly");
            const save = tx.objectStore("saves").get(slot);
            const global = tx.objectStore("globals").get("achievements");
            await new Promise((resolve, reject) => {
                tx.oncomplete = resolve;
                tx.onabort = () => reject(tx.error);
            });
            record = save.result;
            if (global.result !== undefined) {
                if (!("value" in global.result)) throw new Error("原版全局成就记录损坏。");
                awards = global.result.value;
            }
        } finally {
            db.close();
        }
    } else if (store === "localStorage") {
        const raw = localStorage.getItem("dragon_ridge_save_" + slot);
        if (raw !== null) record = JSON.parse(raw);
        const global = localStorage.getItem("dragon_ridge_global_achievements");
        if (global !== null) awards = JSON.parse(global);
    } else throw new Error("请明确选择 indexedDB 或 localStorage。");
    if (!record || typeof record.data !== "object" || record.data === null)
        throw new Error(store + " 的 " + slot + " 号槽位为空或损坏。");
    const file = new Blob([JSON.stringify({...record, achievements: awards})], {type:"application/json"});
    const link = document.createElement("a");
    link.download = "DragonRidge-" + store + "-" + slot + ".json";
    link.href = URL.createObjectURL(file);
    link.click();
    setTimeout(() => URL.revokeObjectURL(link.href), 1000);
}
