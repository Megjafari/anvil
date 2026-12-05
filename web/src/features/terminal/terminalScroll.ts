import type { Terminal } from "@xterm/xterm";

export type TerminalScrollTarget = Pick<
  Terminal,
  "element" | "cols" | "rows" | "scrollLines" | "attachCustomWheelEventHandler"
> & {
  readonly modes: Pick<Terminal["modes"], "mouseTrackingMode">;
};

const wheelUpButton = 64;
const wheelDownButton = 65;
const swipeThresholdPx = 10;
const minimumGlideSpeed = 0.3;
const stopGlideSpeed = 0.03;
const glideFrictionPerFrame = 0.95;
const frameMs = 16;
const staleMoveMs = 80;
const longestFrameMs = 50;

interface Point {
  readonly x: number;
  readonly y: number;
}

export function attachTerminalScroll(terminal: TerminalScrollTarget, send: (data: string) => void): () => void {
  const element = terminal.element;
  if (!element) {
    return () => undefined;
  }

  let origin: Point | null = null;
  let last: Point | null = null;
  let lastMoveAt = 0;
  let velocity = 0;
  let travelled = 0;
  let glide: number | null = null;

  const cellHeight = () => element.getBoundingClientRect().height / terminal.rows;

  const stopGlide = () => {
    if (glide !== null) {
      cancelAnimationFrame(glide);
      glide = null;
    }
  };

  const scrollBy = (distance: number, at: Point) => {
    const step = cellHeight();
    if (!(step > 0)) {
      return;
    }

    travelled += distance;
    while (Math.abs(travelled) >= step) {
      const towardHistory = travelled > 0;
      travelled -= towardHistory ? step : -step;
      scrollOneRow(towardHistory, at);
    }
  };

  const scrollOneRow = (towardHistory: boolean, at: Point) => {
    if (terminal.modes.mouseTrackingMode === "none") {
      terminal.scrollLines(towardHistory ? -1 : 1);
      return;
    }

    const bounds = element.getBoundingClientRect();
    const column = cellIndex(at.x - bounds.left, bounds.width / terminal.cols, terminal.cols);
    const row = cellIndex(at.y - bounds.top, bounds.height / terminal.rows, terminal.rows);
    const button = towardHistory ? wheelUpButton : wheelDownButton;
    send(`\x1b[<${String(button)};${String(column)};${String(row)}M`);
  };

  const startGlide = (at: Point) => {
    let previous = performance.now();
    const frame = (now: number) => {
      const elapsed = Math.min(Math.max(now - previous, 0), longestFrameMs);
      previous = now;
      scrollBy(velocity * elapsed, at);
      velocity *= Math.pow(glideFrictionPerFrame, elapsed / frameMs);
      glide = Math.abs(velocity) < stopGlideSpeed ? null : requestAnimationFrame(frame);
    };
    glide = requestAnimationFrame(frame);
  };

  const wheel = (event: WheelEvent): boolean => {
    if (terminal.modes.mouseTrackingMode === "none") {
      return true;
    }

    event.preventDefault();
    stopGlide();
    scrollBy(-wheelDistance(event, cellHeight(), terminal.rows), { x: event.clientX, y: event.clientY });
    return false;
  };

  const start = (event: TouchEvent) => {
    stopGlide();
    const touch = singleTouch(event);
    origin = touch ? { x: touch.clientX, y: touch.clientY } : null;
    last = null;
    velocity = 0;
    travelled = 0;
  };

  const move = (event: TouchEvent) => {
    const touch = singleTouch(event);
    if (!origin || !touch) {
      return;
    }

    const now = performance.now();
    if (!last) {
      const vertical = Math.abs(touch.clientY - origin.y);
      const horizontal = Math.abs(touch.clientX - origin.x);
      if (vertical < swipeThresholdPx || vertical <= horizontal) {
        return;
      }
      last = { x: touch.clientX, y: touch.clientY };
      lastMoveAt = now;
    }

    event.preventDefault();
    event.stopPropagation();

    const distance = touch.clientY - last.y;
    const elapsed = now - lastMoveAt;
    if (elapsed > 0) {
      velocity = 0.8 * (distance / elapsed) + 0.2 * velocity;
    }
    last = { x: touch.clientX, y: touch.clientY };
    lastMoveAt = now;
    scrollBy(distance, last);
  };

  const end = () => {
    const releasedAt = last;
    const fresh = performance.now() - lastMoveAt < staleMoveMs;
    origin = null;
    last = null;
    if (releasedAt && fresh && Math.abs(velocity) >= minimumGlideSpeed) {
      startGlide(releasedAt);
    }
  };

  terminal.attachCustomWheelEventHandler(wheel);

  const options = { capture: true };
  element.addEventListener("touchstart", start, { ...options, passive: true });
  element.addEventListener("touchmove", move, { ...options, passive: false });
  element.addEventListener("touchend", end, options);
  element.addEventListener("touchcancel", end, options);

  return () => {
    stopGlide();
    terminal.attachCustomWheelEventHandler(() => true);
    element.removeEventListener("touchstart", start, options);
    element.removeEventListener("touchmove", move, options);
    element.removeEventListener("touchend", end, options);
    element.removeEventListener("touchcancel", end, options);
  };
}

function wheelDistance(event: WheelEvent, rowHeight: number, rows: number): number {
  if (event.deltaMode === WheelEvent.DOM_DELTA_LINE) {
    return event.deltaY * rowHeight;
  }
  if (event.deltaMode === WheelEvent.DOM_DELTA_PAGE) {
    return event.deltaY * rowHeight * rows;
  }
  return event.deltaY;
}

function singleTouch(event: TouchEvent): Touch | null {
  return event.touches.length === 1 ? (event.touches[0] ?? null) : null;
}

function cellIndex(offset: number, cellSize: number, count: number): number {
  const index = Math.floor(offset / cellSize) + 1;
  return Math.min(Math.max(index, 1), count);
}
