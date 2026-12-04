import { describe, expect, it } from "vitest";
import { ApiError } from "./http";

describe("ApiError.fromResponse", () => {
  it("reads validation errors with camel case field names", async () => {
    const response = Response.json(
      { title: "One or more validation errors occurred.", errors: { CloneUrl: ["Must be https."] } },
      { status: 400 },
    );

    const error = await ApiError.fromResponse(response);

    expect(error.status).toBe(400);
    expect(error.message).toBe("One or more validation errors occurred.");
    expect(error.validationErrors).toEqual({ cloneUrl: ["Must be https."] });
  });

  it("uses a plain string body as the message", async () => {
    const error = await ApiError.fromResponse(Response.json("Delete the repository's sessions first.", { status: 409 }));

    expect(error.message).toBe("Delete the repository's sessions first.");
  });

  it("falls back to the status when the body is empty", async () => {
    const error = await ApiError.fromResponse(new Response(null, { status: 502 }));

    expect(error.message).toBe("The request failed with status 502.");
    expect(error.isNotFound).toBe(false);
  });
});
