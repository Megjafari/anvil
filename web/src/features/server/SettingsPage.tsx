import { useQuery } from "@tanstack/react-query";
import { fetchCurrentUser } from "../../api/currentUser";
import { PageHeading } from "../../ui/PageHeading";
import { cardClasses, sectionLabelClasses } from "../../ui/styles";
import { AboutSection } from "./AboutSection";
import { CredentialsSection } from "./CredentialsSection";
import { NotificationsSection } from "./NotificationsSection";
import { SessionLimitsSection } from "./SessionLimitsSection";
import { TelegramSection } from "./TelegramSection";

export function SettingsPage() {
  const currentUser = useQuery({
    queryKey: ["currentUser"],
    queryFn: ({ signal }) => fetchCurrentUser(signal),
    staleTime: Infinity,
  });

  return (
    <>
      <PageHeading title="Settings" />
      <div className="flex max-w-4xl flex-col gap-8">
        {currentUser.data && (
          <section aria-labelledby="account" className="flex flex-col gap-3">
            <h2 id="account" className={sectionLabelClasses}>
              Account
            </h2>
            <div className={`${cardClasses} flex flex-col gap-1 px-5 py-4`}>
              <p className="font-medium">Signed in with GitHub</p>
              <p className="font-mono text-sm text-muted">{currentUser.data.login}</p>
            </div>
          </section>
        )}
        <CredentialsSection />
        <TelegramSection />
        <NotificationsSection />
        <SessionLimitsSection />
        <AboutSection />
      </div>
    </>
  );
}
