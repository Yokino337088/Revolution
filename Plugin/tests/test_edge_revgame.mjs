// 运行真实的受控启动脚本，核对旧 Pages 的根地址、内存存档和后台回调。
import assert from "node:assert/strict";
import fs from "node:fs";
import test from "node:test";
import vm from "node:vm";
import { isRevGameEntry, revGameStartSource } from "../edge/revgame-page.js";

test("正式试玩地址可以启动隔离 Player，其他地址与普通回调保持原契约", () => {
    assert.equal(isRevGameEntry("https://yokino337088.github.io/RevGame/"), true);
    assert.equal(isRevGameEntry("https://yokino337088.github.io/RevGame/?exit=1"), false);
    assert.equal(isRevGameEntry("https://yokino337088.github.io/RevGame/automation/"), false);

    const listeners = new Map();
    const timers = new Map();
    const frames = new Map();
    let id = 0;
    const window = {
        URL, location: new URL("https://yokino337088.github.io/RevGame/"),
        document: {
            hidden: true, visibilityState: "hidden",
            querySelector: () => ({ content: "available" }),
            addEventListener: (name, handler) => listeners.set(name, handler)
        },
        performance: { now: () => 5 },
        addEventListener: (name, handler) => listeners.set(name, handler),
        removeEventListener: name => listeners.delete(name),
        requestAnimationFrame: callback => { frames.set(++id, callback); return id; },
        cancelAnimationFrame: value => frames.delete(value),
        setTimeout: (callback, ms) => { timers.set(++id, { callback, ms }); return id; },
        clearTimeout: value => timers.delete(value)
    };
    window.window = window.top = window;
    vm.runInNewContext(revGameStartSource(), window);
    assert.equal(window.revGameAutomationStart, true);
    let configuration;
    const create = (_canvas, config) => { configuration = config; return "instance"; };
    window.createUnityInstance = create;
    listeners.get("load")({ target: { tagName: "SCRIPT", src: window.location.origin + "/RevGame/Build/RevGame.loader.js" } });
    const canvas = { id: "unity-canvas", setAttribute(key, value) { this[key] = value; } };
    assert.equal(window.createUnityInstance(canvas, { arguments: ["-existing"] }), "instance");
    assert.deepEqual(Array.from(configuration.arguments), ["-existing", "-revTestSession"]);
    assert.equal(canvas["data-rev-automation"], "enabled");
    assert.equal(configuration.unityFileSystemInit(), undefined);
    assert.equal(window.createUnityInstance, create);
    const call = window.requestAnimationFrame(function Browser_mainLoop_runner() {});
    assert.equal(frames.size, 0);
    assert.equal([...timers.values()].some(item => item.ms === 100), true);
    assert.equal(canvas.revGameLegacyBackground(0).active, false);
    assert.equal(frames.size, 1);
    window.cancelAnimationFrame(call);
    assert.equal(frames.size, 0);
});

test("WebGL 隔离会话仅在真实隐藏状态下租用慢速定时，归还后恢复原调度", () => {
    const source = fs.readFileSync(new URL("../../RevolutionFrameWork_Unity/Assets/Revolution/Plugins/WebGL/RevWebAutomation.jslib", import.meta.url), "utf8");
    const listeners = new Map();
    const operations = [];
    const canvas = { getAttribute: () => "enabled" };
    const Browser = { mainLoop: {
        func: () => {}, scheduler: () => {}, timingMode: 1, timingValue: 1, method: "rAF",
        pause() { operations.push("pause"); }, resume() { operations.push("resume"); }
    } };
    const doc = {
        visibilityState: "visible", addEventListener: (key, handler) => listeners.set(key, handler),
        removeEventListener: key => listeners.delete(key)
    };
    const library = {};
    const context = {
        Browser, performance: { now: () => 10 }, document: doc,
        Module: { canvas, SendMessage() {} }, setTimeout: () => 1, clearTimeout() {},
        LibraryManager: { library }, mergeInto: Object.assign,
        _emscripten_set_main_loop_timing(mode, value) {
            operations.push([mode, value]);
            Object.assign(Browser.mainLoop, { timingMode: mode, timingValue: value, method: mode === 0 ? "timeout" : "rAF" });
        }
    };
    vm.runInNewContext(source, context);
    context.RevWebAutomation = library.$RevWebAutomation;
    context.RevWebFrameCapture = library.$RevWebFrameCapture;
    assert.equal(context.RevWebAutomation.attach("Revolution.WebAutomation"), 1);
    assert.equal(canvas.revAutomation.background(30).active, false);
    doc.visibilityState = "hidden";
    listeners.get("visibilitychange")();
    assert.equal(canvas.revAutomation.background(30).active, true);
    assert.deepEqual(operations, ["pause", [0, 100], "resume"]);
    assert.equal(canvas.revAutomation.background(0).active, false);
    assert.deepEqual(operations.slice(-3), ["pause", [1, 1], "resume"]);
    context.RevWebAutomation.detach();
    assert.equal(listeners.size, 0);
});
