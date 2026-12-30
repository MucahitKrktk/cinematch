import { cva, type VariantProps } from 'class-variance-authority'

/** Shared with <Link> via `buttonVariants` so navigation can look like a button without nesting. */
export const buttonVariants = cva(
  [
    'inline-flex shrink-0 select-none items-center justify-center gap-2 whitespace-nowrap font-semibold',
    'transition-[background-color,border-color,color,transform,box-shadow] duration-(--motion-fast) ease-standard',
    'active:scale-[0.98] disabled:pointer-events-none disabled:opacity-50',
    '[&_svg]:size-4 [&_svg]:shrink-0',
  ],
  {
    variants: {
      variant: {
        /** The one filled control of a view: white on dark, ink on light. */
        primary: 'bg-solid text-on-solid hover:opacity-90',
        /** Dark translucent control that sits on artwork or surfaces. */
        secondary: 'glass-piece text-media-fg hover:bg-white/20',
        /** The same on the page itself, where there is no artwork behind it. */
        quiet: 'border border-line bg-overlay-active text-fg hover:border-line-strong',
        ghost: 'text-fg-muted hover:bg-overlay-hover hover:text-fg',
        chip: 'glass-piece text-media-fg hover:bg-white/20',
      },
      size: {
        sm: 'h-8 rounded-full px-4 text-[13px]',
        md: 'h-11 rounded-full px-7 text-[14.5px]',
        lg: 'h-13 rounded-full px-8 text-[16.5px]',
        icon: 'size-10 rounded-full',
      },
    },
    defaultVariants: { variant: 'secondary', size: 'md' },
  },
)

export type ButtonVariantProps = VariantProps<typeof buttonVariants>
