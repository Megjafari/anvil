import { useQuery } from "@tanstack/react-query";
import { fetchAgentImages, type AgentImage } from "../../api/server";
import { ErrorMessage } from "../../ui/ErrorMessage";
import { cardClasses, sectionLabelClasses } from "../../ui/styles";

function shortDigest(digest: string): string {
  return digest.replace("sha256:", "").slice(0, 12);
}

function status(image: AgentImage): { readonly label: string; readonly tone: string } {
  if (image.isBehind) {
    return { label: "Behind", tone: "text-attention" };
  }

  if (image.latestDigest === null) {
    return { label: "Registry not reachable", tone: "text-muted" };
  }

  return image.runningDigests.length === 0 ? { label: "No running session uses it", tone: "text-muted" } : { label: "Up to date", tone: "text-success" };
}

export function AboutSection() {
  const images = useQuery({ queryKey: ["server", "agent-images"], queryFn: ({ signal }) => fetchAgentImages(signal) });
  const behind = images.data?.filter((image) => image.isBehind) ?? [];

  return (
    <section aria-labelledby="about" className="flex flex-col gap-3">
      <h2 id="about" className={sectionLabelClasses}>
        About
      </h2>
      <ErrorMessage error={images.error} />
      {images.data && (
        <div className={`${cardClasses} flex flex-col divide-y divide-line/70 text-sm`}>
          <p className="px-4 py-3 text-xs text-muted">
            The agent images sessions start from, compared with what is newest on the registry. A session can only tell which build
            it runs while it is running.
          </p>
          <ul className="divide-y divide-line/70">
            {images.data.map((image) => {
              const shown = status(image);
              return (
                <li key={image.image} className="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1 px-4 py-3">
                  <span className="min-w-0 truncate font-mono text-xs">{image.image}</span>
                  <span className={`text-xs ${shown.tone}`}>
                    {shown.label}
                    {image.isBehind && image.latestDigest && (
                      <span className="font-mono text-muted">
                        {" "}
                        · runs {image.runningDigests.filter((digest) => digest !== image.latestDigest).map(shortDigest).join(", ")}, newest{" "}
                        {shortDigest(image.latestDigest)}
                      </span>
                    )}
                  </span>
                </li>
              );
            })}
          </ul>
          {behind.length > 0 && (
            <div className="flex flex-col gap-2 px-4 py-3">
              <p className="text-xs text-muted">Pull the newest build on the server, then restart the sessions that should get it:</p>
              <pre className="overflow-x-auto rounded-md bg-canvas px-3 py-2 font-mono text-xs">
                {behind.map((image) => `sudo crictl pull ${image.image}`).join("\n")}
              </pre>
            </div>
          )}
        </div>
      )}
    </section>
  );
}
