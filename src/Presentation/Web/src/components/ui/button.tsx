import type { ButtonHTMLAttributes, ReactNode } from 'react'

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> { variant?: 'default' | 'outline' | 'destructive'; children?: ReactNode }
export function Button({ variant = 'default', className = '', children, ...props }: ButtonProps) {
  const styles = variant === 'destructive' ? 'bg-destructive text-white' : variant === 'outline' ? 'border border-border bg-transparent' : 'bg-primary text-primary-foreground'
  return <button className={`inline-flex items-center justify-center gap-2 px-4 py-2 text-sm font-medium ${styles} ${className}`} {...props}>{children}</button>
}
