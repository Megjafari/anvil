import type { ArgoCdApplication, Cluster, Deployment } from "../../api/server";
import { EmptyState } from "../../ui/EmptyState";
import { cardClasses } from "../../ui/styles";

const healthClasses: Record<string, string> = {
  Healthy: "text-success",
  Progressing: "text-accent",
  Suspended: "text-muted",
  Degraded: "text-danger",
  Missing: "text-danger",
};

export function ClusterSections({ cluster }: { readonly cluster: Cluster }) {
  const unready = cluster.deployments.filter((deployment) => deployment.ready < deployment.desired);
  const ready = cluster.deployments.filter((deployment) => deployment.ready >= deployment.desired);

  return (
    <>
      {cluster.hasArgoCd && (
        <section aria-labelledby="argo-cd" className="flex flex-col gap-3">
          <h2 id="argo-cd" className="text-sm font-medium text-muted">
            Argo CD
          </h2>
          {cluster.applications.length === 0 ? (
            <EmptyState title="No applications" />
          ) : (
            <ul className={`${cardClasses} divide-y divide-line/70`}>
              {cluster.applications.map((application) => (
                <ApplicationRow key={`${application.namespace}/${application.name}`} application={application} />
              ))}
            </ul>
          )}
        </section>
      )}
      <section aria-labelledby="deployments" className="flex flex-col gap-3">
        <h2 id="deployments" className="text-sm font-medium text-muted">
          Deployments
        </h2>
        {unready.length > 0 && <DeploymentList deployments={unready} />}
        {ready.length > 0 && (
          <details>
            <summary className="cursor-pointer text-sm text-muted select-none hover:text-ink">
              {ready.length} {ready.length === 1 ? "deployment is" : "deployments are"} ready
            </summary>
            <div className="mt-3">
              <DeploymentList deployments={ready} />
            </div>
          </details>
        )}
        {cluster.deployments.length === 0 && <EmptyState title="No deployments" />}
      </section>
    </>
  );
}

function ApplicationRow({ application }: { readonly application: ArgoCdApplication }) {
  const health = application.health ?? "Unknown";
  const sync = application.sync ?? "Unknown";

  return (
    <li className="flex items-center justify-between gap-4 px-4 py-3 text-sm">
      <div className="flex min-w-0 flex-col gap-0.5">
        <p className="truncate font-medium">{application.name}</p>
        {application.project && <p className="truncate text-xs text-muted">{application.project}</p>}
      </div>
      <p className="flex shrink-0 gap-2 text-xs">
        <span className={healthClasses[health] ?? "text-muted"}>{health}</span>
        <span aria-hidden="true" className="text-muted">·</span>
        <span className={sync === "Synced" ? "text-success" : "text-attention"}>{sync}</span>
      </p>
    </li>
  );
}

function DeploymentList({ deployments }: { readonly deployments: readonly Deployment[] }) {
  return (
    <ul className={`${cardClasses} divide-y divide-line/70`}>
      {deployments.map((deployment) => (
        <li key={`${deployment.namespace}/${deployment.name}`} className="flex items-center justify-between gap-4 px-4 py-3 text-sm">
          <div className="flex min-w-0 flex-col gap-0.5">
            <p className="truncate font-medium">{deployment.name}</p>
            <p className="truncate text-xs text-muted" title={deployment.images.join("\n")}>
              {deployment.namespace}
              {deployment.images[0] && <> · <span className="font-mono">{deployment.images[0]}</span></>}
            </p>
          </div>
          <span className={`shrink-0 text-xs tabular-nums ${deployment.ready >= deployment.desired ? "text-success" : "text-danger"}`}>
            {deployment.ready}/{deployment.desired} ready
          </span>
        </li>
      ))}
    </ul>
  );
}
