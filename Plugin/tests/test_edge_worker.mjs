// 走实际 worker 的消息入口和轮询，使用可控的 Edge API 与本机协议回执。
import assert from "node:assert/strict";
import test from "node:test";

/** 用一个已打开的窗口提供可核对的文档、标签和扩展消息。 */
function fixture() {
    const page = { id: 2, windowId: 24, url: "https://game.test/entry", status: "complete", documentId: "player" };
    const pages = new Map([[2, page]]);
    const listeners = {};
    const queued = [];
    const waiting = new Map();
    const browserKeys = [];
    let stored = {};
    let remembered = {};
    let browserKey;
    let resolvePoll;
    let counter = 2;

    /** Chrome 事件注册时登记生产 worker 所提供的监听函数。 */
    const event = name => ({ addListener: listener => { listeners[name] = listener; } });
    // onUpdated 同时服务常驻解绑和单次导航确认。
    const updates = new Set();
    /** 按普通 JSON HTTP 响应模拟同一端点，保护本轮工单身份。 */
    const response = (value, status = 200) => ({ ok: status === 200, status, json: async () => value });

    globalThis.chrome = {
        runtime: {
            onMessage: event("message"),
            onStartup: event("startup"), onInstalled: event("installed"),
            getURL: name => "chrome-extension://fixture/" + name
        },
        storage: { local: {
            setAccessLevel: async ({ accessLevel }) => assert.equal(accessLevel, "TRUSTED_CONTEXTS"),
            get: async name => ({ [name]: structuredClone(remembered[name]) }),
            set: async value => { remembered = { ...remembered, ...structuredClone(value) }; }
        }, session: {
            get: async name => ({ [name]: structuredClone(stored[name]) }),
            set: async value => { stored = structuredClone(value); }
        } },
        permissions: { contains: async () => true },
        tabs: {
            onUpdated: { addListener: listener => updates.add(listener), removeListener: listener => updates.delete(listener) },
            onRemoved: event("removed"), onReplaced: event("replaced"),
            get: async id => structuredClone(pages.get(id)),
            query: async () => [...pages.values()].map(tab => structuredClone(tab)),
            create: async options => {
                const id = ++counter;
                const tab = { ...options, id, status: "complete", documentId: "doc-" + id };
                pages.set(id, tab);
                return structuredClone(tab);
            },
            update: async (id, options) => {
                const original = pages.get(id);
                Object.assign(original, options);
                if (options.url) {
                    original.documentId += "-next";
                    updates.forEach(listener => listener(id, { status: "loading" }));
                }
                return structuredClone(original);
            },
            remove: async id => { pages.delete(id); listeners.removed(id); }
        },
        scripting: {
            executeScript: async ({ target, func, args }) => {
                const tab = pages.get(target.tabId);
                if (!tab || target.documentIds && !target.documentIds.includes(tab.documentId)) {
                    throw new Error("旧文档已经卸载");
                }
                let result;
                if (func.name === "pageIdentity") {
                    result = { url: tab.url, title: "网页", visibility: tab.active ? "visible" : "hidden" };
                } else if (func.name === "hasRevolution") {
                    result = true;
                } else if (func.name === "pageBackground") {
                    result = { supported: true, active: !tab.active };
                } else if (func.name === "callPage" && args[0] === "runtime.capabilities") {
                    result = { success: true, data: { actions: [], commands: [{ name: "测试/状态" }], gmEnabled: true } };
                }
                return [{ frameId: 0, documentId: tab.documentId, result }];
            }
        },
        alarms: { onAlarm: event("alarm"), create: async () => {}, clear: async () => true },
        debugger: { onDetach: event("detach"), attach: async () => {}, detach: async () => {}, sendCommand: async () => ({}) }
    };
    globalThis.fetch = async (url, options) => {
        const body = JSON.parse(options.body);
        switch (new URL(url).pathname) {
            case "/edge/pair":
                return response({});
            case "/edge/target":
                browserKey = body.key;
                browserKeys.push(browserKey);
                resolvePoll?.(response({ kind: "idle" }));
                resolvePoll = null;
                return response({});
            case "/edge/poll":
                if (body.key !== browserKey) {
                    return response({ message: "租约已过期" }, 409);
                }
                return queued.length ? response(queued.shift()) : new Promise(resolve => { resolvePoll = resolve; });
            case "/edge/result":
                assert.equal(body.key, browserKey);
                waiting.get(body.id)(body.response);
                waiting.delete(body.id);
                return response({});
            default: throw new Error("未知的测试协议路径");
        }
    };

    /** 从扩展面板触发配对和授权，网页消息来源不能调用该入口。 */
    function message(op, fields = {}) {
        return new Promise((resolve, reject) => {
            listeners.message({ op, tabId: 2, ...fields }, { url: chrome.runtime.getURL("popup.html") }, reply => {
                if (reply.ok) {
                    resolve(reply.data);
                } else {
                    reject(new Error(reply.error));
                }
            });
        });
    }

    /** 让实际 worker 从现有配对端点领取一次工单。 */
    function job(action, payload = {}) {
        return new Promise(resolve => {
            const id = crypto.randomUUID();
            waiting.set(id, resolve);
            const command = { kind: "run", id, action, payload, confirm: false };
            if (resolvePoll) {
                resolvePoll(response(command));
                resolvePoll = null;
            } else {
                queued.push(command);
            }
        });
    }
    /** 模拟本机代理重启和 Edge 会话状态消失，长期设备认证和网站许可还在。 */
    function restart() {
        stored = {};
        browserKey = null;
        resolvePoll?.(response({ message: "租约已过期" }, 409));
        resolvePoll = null;
    }
    return { browserKeys, job, message, pages, restart };
}

test("持久认证贯穿后台开页、自动重绑、转发重启和跨站拒绝", { timeout: 6000 }, async () => {
    const { job, message, browserKeys, pages, restart } = fixture();
    await import("../edge/background.js");
    await message("pair", { code: "44321." + "a".repeat(48) });
    const capabilities = await job("runtime.capabilities");
    assert.equal(capabilities.data.edgeTabs, true);
    assert.equal(capabilities.data.gmEnabled, false);
    await message("bind", { siteOrigin: "https://game.test", allowInput: true });
    const bound = await job("web.tab.open", { url: "https://game.test/chapter", active: false, bind: true, waitFor: "revolution" });
    const { tabId } = bound.data;
    assert.equal(bound.data.tabId, tabId);
    assert.equal(bound.data.inputEnabled, true);
    assert.equal(bound.data.visibility, "hidden");
    assert.equal(bound.data.background.active, true);
    assert.equal((await job("runtime.capabilities")).data.commands[0].name, "测试/状态");
    assert.equal((await job("web.tab.navigate", { tabId, mode: "url", url: "https://game.test/new-chapter" })).success, true);
    assert.equal((await job("runtime.capabilities")).data.gmEnabled, true);
    assert.equal((await job("web.target")).data.active, false);
    assert.equal((await job("web.tab.navigate", { tabId, mode: "url", url: "https://other.test/" })).success, true);
    assert.equal((await job("runtime.capabilities")).data.gmEnabled, false);
    const denied = await job("web.tab.bind", { tabId });
    assert.equal(denied.success, false);
    assert.match(denied.message, /授权/);
    assert.equal((await job("web.tab.close", { tabId })).data.closed, true);
    assert.deepEqual([...pages.keys()], [2]);
    assert.equal((await job("web.tabs.list")).data.tabs[0].tabId, 2);
    assert.equal(browserKeys.length, 1);
    restart();
    const rebound = await job("web.tab.bind", { url: "https://game.test/entry", waitFor: "revolution" });
    assert.equal(rebound.data.tabId, 2);
    assert.equal(browserKeys.at(-1), browserKeys[0]);
    await message("disconnect");
    assert.equal(browserKeys.at(-1), null);
});
