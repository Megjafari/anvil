import { toolchains, type Toolchain } from "../../api/repositories";
import { ChevronDownIcon } from "../../ui/icons";
import { inputClasses } from "../../ui/styles";

interface ToolchainSelectProps {
  readonly id: string;
  readonly value: Toolchain;
  readonly onChange: (toolchain: Toolchain) => void;
}

export function ToolchainSelect({ id, value, onChange }: ToolchainSelectProps) {
  return (
    <div className="relative">
      <select
        id={id}
        value={value}
        onChange={(event) => { onChange(event.target.value as Toolchain); }}
        className={`${inputClasses} appearance-none pr-10`}
      >
        {toolchains.map((toolchain) => (
          <option key={toolchain.value} value={toolchain.value}>
            {toolchain.label}
          </option>
        ))}
      </select>
      <span className="pointer-events-none absolute inset-y-0 right-3 flex items-center text-muted">
        <ChevronDownIcon />
      </span>
    </div>
  );
}

export function toolchainLabel(toolchain: Toolchain): string {
  return toolchains.find((candidate) => candidate.value === toolchain)?.label ?? toolchain;
}
