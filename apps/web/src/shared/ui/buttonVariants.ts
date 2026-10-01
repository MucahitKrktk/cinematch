import { cva, type VariantProps } from 'class-variance-authority'

/** Shared with <Link> via `buttonVariants` so navigation can look like a button without nesting. */
export const buttonVariants = cva(
  [
    'inline-flex shrink-0 select-none items-center justify-center gap-2 whitespace-nowrap font-medium',
    'transition-[background-color,border-color,color,transform,box-shadow] duration-(--motion-fast) ease-standard',
    'active:scale-[0.98] disabled:pointer-events-none disabled:opacity-50',
    '[&_svg]:size-4 [&_svg]:shrink-0',
  ],
  {
    variants: {
      variant: {
        /** Cream call-to-action; the only filled accent in the UI. */
        primary: 'bg-cream text-cream-fg shadow-[0_8px_24px_-12px_rgb(243_233_218/0.5)] hover:bg-[#fbf3e7]',
        /** Dark translucent control that sits on artwork or surfaces. */
        secondary: 'border border-white/15 bg-media-scrim/55 text-media-fg backdrop-blur-md hover:border-white/25 hover:bg-media-scrim/70',
        ghost: 'text-fg-muted hover:bg-overlay-hover hover:text-fg',
        chip: 'border border-white/10 bg-white/[0.07] text-media-fg backdrop-blur-md hover:border-white/20 hover:bg-white/[0.12]',
      },
      size: {
        sm: 'h-8 rounded-full px-4 text-[13px]',
        md: 'h-11 rounded-full px-7 text-[14.5px]',
        icon: 'size-10 rounded-full',
      },
    },
    defaultVariants: { variant: 'secondary', size: 'md' },
  },
)

export type ButtonVariantProps = VariantProps<typeof buttonVariants>
