import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { attachTerminalScroll, type TerminalScrollTarget } from "./terminalScroll";

const rowHeight = 20;
const columnWidth = 10;
const threshold = 10;

function fakeTerminal(mouseTrackingMode: TerminalScrollTarget["modes"]["mouseTrackingMode"]) {
  const element = document.createElement("div");
  vi.spyOn(element, "getBoundingClientRect").mockReturnValue(new DOMRect(0, 0, 80 * columnWidth, 24 * rowHeight));
  document.body.append(element);
  const terminal = {
    element,
    cols: 80,
    rows: 24,
    modes: { mouseTrackingMode },
    scrollLines: vi.fn<(amount: number) => void>(),
    wheelHandler: ((): boolean => true) as (event: WheelEvent) => boolean,
    attachCustomWheelEventHandler: (handler: (event: WheelEvent) => boolean) => {
      terminal.wheelHandler = handler;
    },
  };
  return terminal;
}

function wheel(terminal: ReturnType<typeof fakeTerminal>, deltaY: number, deltaMode: number = WheelEvent.DOM_DELTA_PIXEL) {
  const event = new WheelEvent("wheel", { deltaY, deltaMode, clientX: 25, clientY: 45, cancelable: true });
  const handled = terminal.wheelHandler(event);
  return { handled, prevented: event.defaultPrevented };
}

function touch(element: HTMLElement, type: string, points: { x: number; y: number }[]): Event {
  const event = new Event(type, { bubbles: true, cancelable: true });
  Object.defineProperty(event, "touches", { value: points.map((point) => ({ clientX: point.x, clientY: point.y })) });
  element.dispatchEvent(event);
  return event;
}

function beginSwipe(element: HTMLElement, x: number, y: number, direction: 1 | -1): number {
  touch(element, "touchstart", [{ x, y }]);
  const claimedAt = y + direction * threshold;
  touch(element, "touchmove", [{ x, y: claimedAt }]);
  return claimedAt;
}

describe("attachTerminalScroll", () => {
  let terminal: ReturnType<typeof fakeTerminal>;
  let send: ReturnType<typeof vi.fn<(data: string) => void>>;
  let detach: () => void;

  beforeEach(() => {
    vi.useFakeTimers();
    terminal = fakeTerminal("vt200");
    send = vi.fn<(data: string) => void>();
    detach = attachTerminalScroll(terminal, send);
  });

  afterEach(() => {
    detach();
    terminal.element.remove();
    vi.useRealTimers();
  });

  it("sends a wheel up at the touched cell when swiping down", () => {
    const y = beginSwipe(terminal.element, 55, 90, 1);
    const move = touch(terminal.element, "touchmove", [{ x: 55, y: y + rowHeight }]);

    expect(send).toHaveBeenCalledExactlyOnceWith("\x1b[<64;6;7M");
    expect(move.defaultPrevented).toBe(true);
  });

  it("sends a wheel down when swiping up", () => {
    const y = beginSwipe(terminal.element, 0, 310, -1);
    touch(terminal.element, "touchmove", [{ x: 0, y: y - 2 * rowHeight }]);

    expect(send.mock.calls).toEqual([["\x1b[<65;1;14M"], ["\x1b[<65;1;14M"]]);
  });

  it("waits until the swipe is long enough", () => {
    const y = beginSwipe(terminal.element, 0, 100, 1);
    touch(terminal.element, "touchmove", [{ x: 0, y: y + rowHeight / 2 }]);

    expect(send).not.toHaveBeenCalled();

    touch(terminal.element, "touchmove", [{ x: 0, y: y + rowHeight }]);

    expect(send).toHaveBeenCalledOnce();
  });

  it("leaves a tap with a small wobble to the terminal", () => {
    touch(terminal.element, "touchstart", [{ x: 0, y: 100 }]);
    const move = touch(terminal.element, "touchmove", [{ x: 3, y: 100 + threshold - 1 }]);

    expect(move.defaultPrevented).toBe(false);
    expect(send).not.toHaveBeenCalled();
  });

  it("leaves sideways movement alone", () => {
    touch(terminal.element, "touchstart", [{ x: 0, y: 100 }]);
    const move = touch(terminal.element, "touchmove", [{ x: 60, y: 130 }]);

    expect(move.defaultPrevented).toBe(false);
    expect(send).not.toHaveBeenCalled();
  });

  it("ignores swipes with two fingers", () => {
    touch(terminal.element, "touchstart", [
      { x: 0, y: 100 },
      { x: 50, y: 100 },
    ]);
    const move = touch(terminal.element, "touchmove", [
      { x: 0, y: 300 },
      { x: 50, y: 300 },
    ]);

    expect(send).not.toHaveBeenCalled();
    expect(move.defaultPrevented).toBe(false);
  });

  it("starts over after the finger is lifted", () => {
    const y = beginSwipe(terminal.element, 0, 100, 1);
    touch(terminal.element, "touchmove", [{ x: 0, y: y + rowHeight / 2 }]);
    touch(terminal.element, "touchend", []);
    const next = beginSwipe(terminal.element, 0, 100, 1);
    touch(terminal.element, "touchmove", [{ x: 0, y: next + rowHeight / 2 }]);

    expect(send).not.toHaveBeenCalled();
  });

  it("stops listening once detached", () => {
    detach();
    touch(terminal.element, "touchstart", [{ x: 0, y: 100 }]);
    touch(terminal.element, "touchmove", [{ x: 0, y: 200 }]);
    touch(terminal.element, "touchmove", [{ x: 0, y: 400 }]);

    expect(send).not.toHaveBeenCalled();
  });

  it("keeps gliding after a quick swipe and slows down to a stop", () => {
    const y = beginSwipe(terminal.element, 0, 100, 1);
    vi.advanceTimersByTime(16);
    touch(terminal.element, "touchmove", [{ x: 0, y: y + rowHeight }]);
    touch(terminal.element, "touchend", []);
    const whileTouching = send.mock.calls.length;

    vi.advanceTimersByTime(200);
    const afterAMoment = send.mock.calls.length;
    vi.advanceTimersByTime(5000);
    const settled = send.mock.calls.length;
    vi.advanceTimersByTime(5000);

    expect(afterAMoment).toBeGreaterThan(whileTouching);
    expect(settled).toBeGreaterThan(afterAMoment);
    expect(send.mock.calls.length).toBe(settled);
    expect(send.mock.calls.every(([data]) => data.startsWith("\x1b[<64;"))).toBe(true);
  });

  it("does not glide after a slow swipe", () => {
    const y = beginSwipe(terminal.element, 0, 100, 1);
    vi.advanceTimersByTime(500);
    touch(terminal.element, "touchmove", [{ x: 0, y: y + rowHeight }]);
    touch(terminal.element, "touchend", []);
    const whileTouching = send.mock.calls.length;

    vi.advanceTimersByTime(1000);

    expect(send.mock.calls.length).toBe(whileTouching);
  });

  it("stops gliding when the finger touches again", () => {
    const y = beginSwipe(terminal.element, 0, 100, 1);
    vi.advanceTimersByTime(16);
    touch(terminal.element, "touchmove", [{ x: 0, y: y + rowHeight }]);
    touch(terminal.element, "touchend", []);
    vi.advanceTimersByTime(100);
    touch(terminal.element, "touchstart", [{ x: 0, y: 300 }]);
    const stoppedAt = send.mock.calls.length;

    vi.advanceTimersByTime(1000);

    expect(send.mock.calls.length).toBe(stoppedAt);
  });

  it("scrolls the terminal itself when the program does not track the mouse", () => {
    const plain = fakeTerminal("none");
    const detachPlain = attachTerminalScroll(plain, send);

    const y = beginSwipe(plain.element, 0, 100, 1);
    touch(plain.element, "touchmove", [{ x: 0, y: y + rowHeight }]);

    expect(plain.scrollLines).toHaveBeenCalledExactlyOnceWith(-1);
    expect(send).not.toHaveBeenCalled();
    detachPlain();
    plain.element.remove();
  });

  it("turns a mouse wheel notch into one wheel event per row it covers", () => {
    const result = wheel(terminal, 100);

    expect(result).toEqual({ handled: false, prevented: true });
    expect(send.mock.calls).toEqual(Array.from({ length: 5 }, () => ["\x1b[<65;3;3M"]));
  });

  it("scrolls toward the history when the wheel moves up", () => {
    wheel(terminal, -2 * rowHeight);

    expect(send.mock.calls).toEqual([["\x1b[<64;3;3M"], ["\x1b[<64;3;3M"]]);
  });

  it("counts lines when the wheel reports lines", () => {
    wheel(terminal, 3, WheelEvent.DOM_DELTA_LINE);

    expect(send).toHaveBeenCalledTimes(3);
  });

  it("adds up small trackpad movements", () => {
    wheel(terminal, 5);
    wheel(terminal, 5);
    wheel(terminal, 5);

    expect(send).not.toHaveBeenCalled();

    wheel(terminal, 5);

    expect(send).toHaveBeenCalledOnce();
  });

  it("leaves the wheel to the terminal when the program does not track the mouse", () => {
    const plain = fakeTerminal("none");
    const detachPlain = attachTerminalScroll(plain, send);

    expect(wheel(plain, 100)).toEqual({ handled: true, prevented: false });
    expect(send).not.toHaveBeenCalled();
    detachPlain();
    plain.element.remove();
  });

  it("gives the wheel back to the terminal once detached", () => {
    detach();

    expect(wheel(terminal, 100).handled).toBe(true);
    expect(send).not.toHaveBeenCalled();
  });
});
