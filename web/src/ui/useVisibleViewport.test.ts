import { act, renderHook } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { useVisibleViewport } from "./useVisibleViewport";

class FakeVisualViewport extends EventTarget {
  height = 800;
  offsetTop = 0;

  showKeyboard(height: number, offsetTop: number): void {
    this.height = height;
    this.offsetTop = offsetTop;
    this.dispatchEvent(new Event("resize"));
  }

  pan(offsetTop: number): void {
    this.offsetTop = offsetTop;
    this.dispatchEvent(new Event("scroll"));
  }
}

describe("useVisibleViewport", () => {
  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it("is unknown without a visual viewport", () => {
    vi.stubGlobal("visualViewport", undefined);

    const { result } = renderHook(() => useVisibleViewport());

    expect(result.current).toBeNull();
  });

  it("follows the keyboard as it opens and the page pans", () => {
    const viewport = new FakeVisualViewport();
    vi.stubGlobal("visualViewport", viewport);
    const { result } = renderHook(() => useVisibleViewport());

    expect(result.current).toEqual({ height: 800, offsetTop: 0 });

    act(() => {
      viewport.showKeyboard(450, 120);
    });
    expect(result.current).toEqual({ height: 450, offsetTop: 120 });

    act(() => {
      viewport.pan(80);
    });
    expect(result.current).toEqual({ height: 450, offsetTop: 80 });
  });

  it("stops listening once unmounted", () => {
    const viewport = new FakeVisualViewport();
    const removed = vi.spyOn(viewport, "removeEventListener");
    vi.stubGlobal("visualViewport", viewport);

    renderHook(() => useVisibleViewport()).unmount();

    expect(removed.mock.calls.map(([type]) => type)).toEqual(["resize", "scroll"]);
  });
});
