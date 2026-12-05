import { useSyncExternalStore } from "react";

export interface VisibleViewport {
  readonly height: number;
  readonly offsetTop: number;
}

let latest: VisibleViewport | null = null;

function subscribe(onChange: () => void): () => void {
  const viewport = window.visualViewport;
  if (!viewport) {
    return () => undefined;
  }

  viewport.addEventListener("resize", onChange);
  viewport.addEventListener("scroll", onChange);
  return () => {
    viewport.removeEventListener("resize", onChange);
    viewport.removeEventListener("scroll", onChange);
  };
}

function read(): VisibleViewport | null {
  const viewport = window.visualViewport;
  if (!viewport) {
    return null;
  }

  if (latest?.height !== viewport.height || latest.offsetTop !== viewport.offsetTop) {
    latest = { height: viewport.height, offsetTop: viewport.offsetTop };
  }
  return latest;
}

export function useVisibleViewport(): VisibleViewport | null {
  return useSyncExternalStore(subscribe, read, () => null);
}
