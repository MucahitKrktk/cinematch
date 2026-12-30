import { useId, type SVGProps } from 'react'

/**
 * Our own glyph for Kaydır: a film card being pushed aside from the one behind it. Same drawing as the app's icon font
 * (`apps/mobile/tool/make_icon_font.py`). With `fill-current` the front card turns solid and the play mark is cut out.
 */
export function SwipeIcon({ strokeWidth = 1.75, ...props }: SVGProps<SVGSVGElement>) {
  const mask = useId()
  const play = 'M15.75 12 12.75 13.73V10.27Z'
  return (
    <svg viewBox="0 0 24 24" width={24} height={24} fill="none" stroke="currentColor" strokeWidth={strokeWidth} strokeLinecap="round" strokeLinejoin="round" {...props}>
      <mask id={mask} maskUnits="userSpaceOnUse" x="0" y="0" width="24" height="24">
        <rect width="24" height="24" fill="#fff" stroke="none" />
        <path d={play} fill="#000" stroke="#000" strokeWidth={1.1} />
      </mask>
      <path d="M7.1 5H4.9A2.4 2.4 0 0 0 2.5 7.4V16.2A2.4 2.4 0 0 0 4.48 18.56" fill="none" transform="rotate(-8 5 12)" />
      <g transform="rotate(11 13.9 12)">
        <rect x="9.1" y="4.7" width="9.6" height="14.6" rx="2.7" mask={`url(#${mask})`} />
        <path d={play} fill="currentColor" strokeWidth={1.1} className="in-[.fill-current]:hidden" />
      </g>
    </svg>
  )
}
