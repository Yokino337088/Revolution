// 使用可检查的浏览器 API 回执验证输入顺序，真实浏览器验收另走已打开的 Edge。
import assert from "node:assert/strict";
import test from "node:test";
import { runInput } from "../edge/input.js";

/** 固定一个标签页、文档和视口，记录所有浏览器动作。 */
function browserFixture() {
    const actions = [];
    globalThis.chrome = { debugger: {
        // 记录扩展拥有的 attach/detach，确保输入结束后连接已释放。
        attach: async target => actions.push(["attach", target]),
        detach: async target => actions.push(["detach", target]),
        sendCommand: async (target, method, data) => {
            assert.equal(target.tabId, 73);
            if (method === "Page.getFrameTree") {
                return { frameTree: { frame: { loaderId: "unique" } } };
            }
            assert.match(method, /^Input\./);
            actions.push([method, data]);
        }
    } };
    // 稳定视口用来检查所有输入坐标。
    const viewport = async () => ({ width: 800, height: 600 });
    return { actions, viewport, target: { tabId: 73 } };
}

test("中途松手、按键、滚轮和触点使用浏览器原生输入", async () => {
    const { actions, viewport, target } = browserFixture();
    const result = await runInput(target, [
        { type: "mouseDown", x: 5, y: 7 }, { type: "move", x: 9, y: 8 },
        { type: "wheel", x: 9, y: 8, deltaY: 90 },
        { type: "keyDown", key: "Control" }, { type: "keyPress", key: "a" },
        { type: "text", text: "围棋" }, { type: "touchStart", points: [{ x: 8, y: 8, id: 0 }] }
    ], viewport, new AbortController().signal);
    assert.equal(result.dispatched, 7);
    assert.equal(actions[2][1].buttons, 1);
    assert.equal(actions.find(([, data]) => data.key === "a")[1].modifiers, 2);
    assert.deepEqual(actions.slice(-4).map(([method]) => method),
        ["Input.dispatchTouchEvent", "Input.dispatchMouseEvent", "Input.dispatchKeyEvent", "detach"]);
});

test("非法后续坐标在首个事件前就停止", async () => {
    const { actions, viewport, target } = browserFixture();
    await assert.rejects(runInput(target, [{ type: "click", x: 20, y: 20 }, { type: "move", x: 800, y: 0 }],
        viewport, new AbortController().signal), /超出/);
    assert.deepEqual(actions, []);
});
