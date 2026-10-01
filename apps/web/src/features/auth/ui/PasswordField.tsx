import { Eye, EyeOff } from 'lucide-react'
import { useState, type ComponentProps } from 'react'
import { TextField } from '@/shared/ui/TextField'

export function PasswordField(props: Omit<ComponentProps<typeof TextField>, 'type' | 'end'>) {
  const [visible, setVisible] = useState(false)
  const Icon = visible ? EyeOff : Eye

  return (
    <TextField
      {...props}
      type={visible ? 'text' : 'password'}
      end={
        <button
          type="button"
          onClick={() => setVisible((v) => !v)}
          aria-label={visible ? 'Şifreyi gizle' : 'Şifreyi göster'}
          aria-pressed={visible}
          className="grid size-9 place-items-center rounded-full text-fg-subtle transition-colors duration-(--motion-fast) hover:bg-overlay-hover hover:text-fg"
        >
          <Icon aria-hidden className="size-4" />
        </button>
      }
    />
  )
}
