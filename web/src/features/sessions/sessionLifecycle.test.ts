import { describe, expect, it } from "vitest";
import type { Session, SessionActivity, SessionState } from "../../api/sessions";
import { byAttentionThenNewest, describeSessionState, describeSessionStatus } from "./sessionLifecycle";

function session(state: SessionState, activity: SessionActivity | null, createdAt = "2026-12-04T10:00:00Z"): Session {
  return { id: createdAt, repositoryId: "r", name: null, state, createdAt, endedAt: null, failureReason: null, activity, activityChangedAt: null };
}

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

describe("describeSessionStatus", () => {
  it.each<[SessionState, SessionActivity | null, string]>([
    ["Running", "Working", "Working"],
    ["Running", "WaitingForInput", "Needs you"],
    ["Running", "Idle", "Done"],
    ["Running", null, "Running"],
    ["Stopped", "Working", "Stopped"],
    ["Failed", null, "Failed"],
  ])("%s with %s reads %s", (state, activity, label) => {
    expect(describeSessionStatus(session(state, activity)).label).toBe(label);
  });
});

describe("byAttentionThenNewest", () => {
  it("puts sessions that need you first, then the newest", () => {
    const older = session("Running", "WaitingForInput", "2026-12-04T09:00:00Z");
    const newest = session("Running", "Working", "2026-12-04T11:00:00Z");
    const middle = session("Stopped", null, "2026-12-04T10:00:00Z");

    expect([middle, newest, older].sort(byAttentionThenNewest)).toEqual([older, newest, middle]);
  });
});
