import type { ButtonHTMLAttributes, Ref } from 'react'
import { cn } from '@/shared/lib/cn'
import { buttonVariants, type ButtonVariantProps } from './buttonVariants'

type ButtonProps = ButtonHTMLAttributes<HTMLButtonElement> & ButtonVariantProps & { ref?: Ref<HTMLButtonElement> }

export function Button({ className, variant, size, type = 'button', ...props }: ButtonProps) {
  return <button type={type} className={cn(buttonVariants({ variant, size }), className)} {...props} />
}
