import type { ReactNode } from 'react'

export interface LegalSection {
  heading: string
  body: ReactNode
}

/** Long-form reading layout shared by the privacy policy and the terms. */
export function LegalDocument({ eyebrow, title, updated, intro, sections }: { eyebrow: string; title: string; updated: string; intro: string; sections: LegalSection[] }) {
  return (
    <article className="px-(--gutter) pt-6 pb-20 sm:pt-10">
      <header className="animate-rise-in">
        <p className="text-eyebrow font-medium text-fg-muted uppercase">{eyebrow}</p>
        <h1 className="mt-4 font-display text-display font-semibold text-fg">{title}</h1>
        <p className="mt-4 max-w-2xl text-[16px] leading-relaxed text-fg-muted">{intro}</p>
        <p className="mt-3 text-[13px] text-fg-subtle">Son güncelleme: {updated}</p>
      </header>

      <div className="mt-10 flex max-w-2xl flex-col gap-9">
        {sections.map((section, i) => (
          <section key={section.heading} aria-labelledby={`legal-${i}`}>
            <h2 id={`legal-${i}`} className="font-display text-[1.5rem] leading-tight font-semibold text-fg">
              {section.heading}
            </h2>
            <div className="mt-3 space-y-3 text-[15px] leading-relaxed text-fg-muted [&_li]:ml-5 [&_li]:list-disc [&_strong]:font-medium [&_strong]:text-fg">{section.body}</div>
          </section>
        ))}
      </div>
    </article>
  )
}
