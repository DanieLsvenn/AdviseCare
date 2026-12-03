"use client";

import { useEffect, useRef, useState, type ReactNode } from "react";
import { cn } from "@/lib/cn";
import { Avatar } from "@/components/ui/avatar";
import { Icon } from "@/components/ui/icon";
import { SignOutButton } from "@/components/auth/sign-out-button";
import {
  ApiWorkspace,
  type ApiWorkspaceDefinition,
} from "@/components/workspace/api-workspace";

export interface SettingsSection {
  key: string;
  label: string;
  icon: string;
  definitions: ApiWorkspaceDefinition[];
}

/**
 * Settings open as a window over the current page (the page stays where it
 * was behind it): sections down the left, the chosen section on the right.
 * Built on <dialog> like the Drawer: focus trap, Esc and the top layer come
 * from the platform, and the record drawers of a section stack above it.
 */
export function SettingsDialog({
  sections,
  title,
  closeLabel,
  triggerLabel,
  triggerClassName,
  accountName,
  accountDetail,
  accountInitials,
  children,
}: {
  sections: SettingsSection[];
  title: string;
  closeLabel: string;
  triggerLabel: string;
  triggerClassName?: string;
  accountName: string;
  accountDetail?: string;
  accountInitials: string;
  /** The trigger's icon. */
  children: ReactNode;
}) {
  const ref = useRef<HTMLDialogElement>(null);
  const [open, setOpen] = useState(false);
  const [activeKey, setActiveKey] = useState(sections[0]?.key);
  const active = sections.find((section) => section.key === activeKey) ?? sections[0];

  useEffect(() => {
    const dialog = ref.current;
    if (!dialog) return;
    if (open && !dialog.open) dialog.showModal();
    if (!open && dialog.open) dialog.close();
  }, [open]);

  return (
    <>
      <button
        type="button"
        aria-label={triggerLabel}
        title={triggerLabel}
        aria-haspopup="dialog"
        className={triggerClassName}
        onClick={() => setOpen(true)}
      >
        {children}
      </button>
      <dialog
        ref={ref}
        aria-labelledby="settings-dialog-title"
        onCancel={(event) => {
          // Esc in a record drawer opened from a section closes only that drawer
          if (event.target !== ref.current) return;
          event.preventDefault();
          setOpen(false);
        }}
        onClick={(event) => {
          if (event.target === ref.current) setOpen(false);
        }}
        className="m-auto h-[min(44rem,calc(100dvh-2rem))] w-[calc(100%-2rem)] max-w-[60rem] overflow-hidden rounded-xl border border-rule bg-paper p-0 text-text shadow-popover backdrop:bg-text/40 open:animate-fade-in"
      >
        {open ? (
          <div className="flex h-full flex-col">
            <header className="flex h-14 shrink-0 items-center gap-space-md border-b border-rule px-space-lg">
              <h2 id="settings-dialog-title" className="text-lg font-semibold text-text">
                {title}
              </h2>
              <button
                type="button"
                onClick={() => setOpen(false)}
                aria-label={closeLabel}
                className="-mr-1.5 ml-auto flex size-8 items-center justify-center rounded-md text-text-muted transition-colors hover:bg-ink-wash hover:text-text"
              >
                <Icon name="close" className="text-[20px]" />
              </button>
            </header>

            <div className="flex min-h-0 flex-1 flex-col md:flex-row">
              <aside className="flex shrink-0 flex-col border-b border-rule bg-paper-tint md:w-56 md:border-b-0 md:border-r">
                <nav
                  aria-label={title}
                  className="flex gap-1 overflow-x-auto p-space-sm [scrollbar-width:none] md:flex-1 md:flex-col md:overflow-visible"
                >
                  {sections.map((section) => {
                    const isActive = section.key === active?.key;
                    return (
                      <button
                        type="button"
                        key={section.key}
                        aria-current={isActive ? "page" : undefined}
                        onClick={() => setActiveKey(section.key)}
                        className={cn(
                          "flex min-h-9 shrink-0 items-center gap-2.5 whitespace-nowrap rounded-md px-3 py-1.5 text-left text-[0.9375rem] transition-colors duration-150 md:whitespace-normal",
                          isActive
                            ? "bg-ink-wash font-semibold text-ink"
                            : "text-text-muted hover:bg-paper hover:text-text",
                        )}
                      >
                        <Icon name={section.icon} filled={isActive} className="text-[20px]" />
                        {section.label}
                      </button>
                    );
                  })}
                </nav>
                <div className="hidden items-center gap-2.5 border-t border-rule p-space-md md:flex">
                  <Avatar initials={accountInitials} className="size-8" />
                  <div className="min-w-0 flex-1 leading-tight">
                    <p className="truncate text-sm font-semibold text-text">{accountName}</p>
                    {accountDetail ? (
                      <p className="truncate text-[0.75rem] text-text-faint">{accountDetail}</p>
                    ) : null}
                  </div>
                  <SignOutButton compact />
                </div>
              </aside>

              <div className="min-h-0 min-w-0 flex-1 overflow-y-auto p-space-lg">
                {active ? (
                  <div className="flex flex-col gap-space-lg" key={active.key}>
                    {active.definitions.map((definition, index) => (
                      <ApiWorkspace
                        key={`${active.key}:${definition.listPath}`}
                        definition={index > 0 ? { ...definition, embedded: true } : definition}
                      />
                    ))}
                  </div>
                ) : null}
              </div>
            </div>
          </div>
        ) : null}
      </dialog>
    </>
  );
}
