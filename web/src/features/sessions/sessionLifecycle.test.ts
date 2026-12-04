import { describe, expect, it } from "vitest";
import type { SessionState } from "../../api/sessions";
import { describeSessionState } from "./sessionLifecycle";

describe("describeSessionState", () => {
  it.each<[SessionState, boolean, boolean]>([
    ["Starting", false, true],
    ["Running", false, true],
    ["Stopped", true, false],
    ["Failed", true, false],
  ])("%s can start: %s, can stop: %s", (state, canStart, canStop) => {
    expect(describeSessionState(state)).toMatchObject({ canStart, canStop });
  });
});
