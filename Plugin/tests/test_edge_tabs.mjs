// 验证 Edge 标签接口的参数、会话范围和清理顺序。浏览器回执由可控夹具提供。
import assert from "node:assert/strict";
import test from "node:test";
import { runTabAction, webUrl } from "../edge/tabs.js";

/** 提供两扇原有窗口和一扇未授权的窗口，记录扩展调用的浏览器方法。 */
function fixture() {
    const state = { windowId: 5, windows: [5, 8], tabs: { 10: { created: false } }, target: { tabId: 10 } };
    const all = new Map([
        [10, { id: 10, windowId: 5, url: "https://example.test/start", status: "complete" }],
        [20, { id: 20, windowId: 9, url: "https://unrelated.test/", status: "complete" }]
    ]);
    const calls = [];
    const updates = new Set();
    let next = 21;

    /** 假浏览器返回和 Edge 一致的标签结构。 */
    function create(options) {
        calls.push(["create", options]);
        const tab = { ...options, id: next++, status: "loading" };
        all.set(tab.id, tab);
        return tab;
    }

    globalThis.chrome = {
        tabs: {
            onUpdated: { addListener: listener => updates.add(listener), removeListener: listener => updates.delete(listener) },
            create,
            // 返回窗口内当前存在的标签及独立状态。
            query: async options => [...all.values()].filter(tab => !options.windowId || tab.windowId === options.windowId),
            get: async id => all.get(id),
            // 导航后浏览器报告加载中，修改静音和固定等属性则保留加载状态。
            update: async (id, options) => {
                calls.push(["update", id, options]);
                return Object.assign(all.get(id), options, options.url ? { status: "loading" } : {});
            },
            // 重载和历史导航只记录 Edge 提交。
            reload: async (id, options) => { calls.push(["reload", id, options]); updates.forEach(listener => listener(id, { status: "loading" })); },
            goBack: async id => { calls.push(["back", id]); updates.forEach(listener => listener(id, { status: "loading" })); },
            goForward: async id => { calls.push(["forward", id]); updates.forEach(listener => listener(id, { status: "loading" })); },
            // 对测试范围内的页面返回 Edge 分配的另一个 tabId。
            duplicate: async id => create({ windowId: all.get(id).windowId, url: all.get(id).url }),
            move: async (id, options) => Object.assign(all.get(id), options),
            group: async options => { calls.push(["group", options]); return 3; },
            ungroup: async ids => calls.push(["ungroup", ids]),
            remove: async id => { calls.push(["remove", id]); all.delete(id); },
            getZoom: async id => all.get(id).zoom ?? 1,
            setZoom: async (id, zoom) => { all.get(id).zoom = zoom; },
            setZoomSettings: async (id, options) => calls.push(["zoom", id, options])
        },
        windows: {
            // 创建的是同一 Edge 会话内的另一个窗口。
            create: async options => ({ id: 11, tabs: [create({ ...options, windowId: 11 })] }),
            update: async (id, options) => calls.push(["focus", id, options])
        }
    };

    /** 通过生产分发器执行命令，各用例保留自己的窗口和登记状态。 */
    function run(name, args = {}, confirm = false) {
        return runTabAction(name, args, confirm, {
            state,
            save: async () => { calls.push(["save"]); },
            // 仅释放命中旧页面的绑定；配对、窗口和标签登记仍继续使用。
            release: async id => {
                if (state.target?.tabId === id) {
                    state.target = null;
                    calls.push(["release", id]);
                }
            },
            bind: async ({ tabId: id, ...options }) => {
                state.target = { tabId: id };
                return { tabId: id, waitFor: options.waitFor };
            }
        });
    }
    return { state, all, calls, run, updates };
}

test("新开、列表、历史导航、切换和关页后仍能继续控制 Edge", async () => {
    const { run, calls, state } = fixture();
    const opened = await run("web.tab.open", { url: "https://example.test/game", active: false });
    assert.equal(opened.windowId, 5);
    assert.equal(opened.active, false);
    assert.equal(opened.status, "loading");
    const { tabId } = opened;
    assert.deepEqual((await run("web.tabs.list")).tabs.map(tab => tab.tabId), [10, tabId]);
    await run("web.tab.bind", { tabId, waitFor: "revolution" });
    const nav = await run("web.tab.navigate", { tabId, mode: "url", url: "https://example.test/other" });
    assert.equal(nav.navigationStarted, true);
    assert.equal(nav.bound, false);
    assert.equal(state.target, null);
    await run("web.tab.navigate", { tabId, mode: "back" });
    await run("web.tab.navigate", { tabId, mode: "forward" });
    await run("web.tab.navigate", { tabId, mode: "reload", bypassCache: true });
    assert.deepEqual(calls.slice(-3), [["back", tabId], ["forward", tabId], ["reload", tabId, { bypassCache: true }]]);
    await run("web.tab.activate", { tabId, focusWindow: true });
    assert.deepEqual(calls.at(-1), ["focus", 5, { focused: true }]);
    assert.equal((await run("web.tab.close", { tabId })).closed, true);
    assert.equal((await run("web.tab.close", { tabId })).closed, true);
    assert.deepEqual((await run("web.tabs.list")).tabs.map(tab => tab.tabId), [10]);
    assert.equal(calls.filter(([type]) => type === "remove").length, 1);
});

test("新窗口、复制、分组、重排和缩放使用当前会话的 Edge API", async () => {
    const { run, calls } = fixture();
    const tab = await run("web.tab.open", { url: "http://example.test:18773/", newWindow: true, active: false });
    const copy = await run("web.tab.duplicate", { tabId: tab.tabId });
    assert.equal(tab.windowId, 11);
    assert.equal(copy.windowId, 11);
    const group = await run("web.tabs.group", { tabIds: [tab.tabId, copy.tabId] });
    assert.equal(group.groupId, 3);
    await run("web.tabs.group", { tabIds: [copy.tabId], grouped: false });
    assert.deepEqual(calls.at(-1), ["ungroup", [copy.tabId]]);
    await run("web.tab.move", { tabId: tab.tabId, index: 1, windowId: 5 });
    const configured = await run("web.tab.configure", { tabId: tab.tabId, pinned: true, muted: true, zoom: 1.25 });
    assert.equal(configured.windowId, 5);
    assert.equal(configured.pinned, true);
    assert.equal(configured.zoom, 1.25);
    assert.ok(calls.some(([type, id, settings]) => type === "zoom" && id === tab.tabId && settings.scope === "per-tab"));
});

test("拒绝未登记标签与窗口，关闭已存在的用户页需要确认", async () => {
    const { run, calls, all } = fixture();
    await assert.rejects(run("web.tab.close", { tabId: 20 }, true), /尚未加入/);
    await assert.rejects(run("web.tab.open", { url: "https://example.test/", windowId: 9 }), /窗口尚未加入/);
    await assert.rejects(run("web.tab.close", { tabId: 10 }), /明确确认/);
    assert.throws(() => webUrl("edge://settings"), /HTTP/);
    assert.throws(() => webUrl("https://user:pw@example.test/"), /密码/);
    assert.throws(() => webUrl("javascript:alert(1)"), /HTTP/);
    assert.equal(calls.length, 0);
    assert.equal((await run("web.tab.close", { tabId: 10 }, true)).closed, true);
    assert.equal(all.has(20), true);
});

test("历史导航等 Edge 报告开始后才释放给下一步", async () => {
    const { run, updates } = fixture();
    let acknowledged = false;
    chrome.tabs.goBack = async () => {};
    const result = run("web.tab.navigate", { tabId: 10, mode: "back" }).then(value => {
        acknowledged = true;
        return value;
    });
    await new Promise(resolve => setImmediate(resolve));
    assert.equal(acknowledged, false);
    updates.forEach(listener => listener(10, { status: "loading" }));
    assert.equal((await result).navigationStarted, true);
    assert.equal(updates.size, 0);
});
