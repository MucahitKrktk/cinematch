/** Moods offered as discovery entry points. `key` is the stable value sent to the API/URL. */
export const moods = [
  { key: 'calm', label: 'Sakin' },
  { key: 'thrilling', label: 'Heyecanlı' },
  { key: 'thoughtful', label: 'Düşünceli' },
  { key: 'fun', label: 'Eğlenceli' },
  { key: 'romantic', label: 'Romantik' },
  { key: 'dark', label: 'Karanlık' },
] as const

export type MoodKey = (typeof moods)[number]['key']
