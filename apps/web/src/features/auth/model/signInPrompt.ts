import { useSyncExternalStore } from 'react'

/** Why a guest is being asked to sign in: said in the prompt, so the request never comes out of nowhere. */
export interface SignInReason {
  title: string
  body: string
}

/** What a guest tried to do, in the words the prompt uses. */
export const signInReasons = {
  watchlist: { title: 'İzleme listen seni bekliyor', body: 'Yapımları izleme listene eklemek için ücretsiz bir hesap oluştur; listen her cihazında seninle gelir.' },
  watched: { title: 'İzlediklerini kaydet', body: 'İzlediklerini işaretlemek için bir hesap gerekli; önerilerin de izlediklerine göre şekillenir.' },
  taste: { title: 'Zevkini tanıyalım', body: 'Beğenilerin ve favorilerin önerilerini kişiselleştirir. Kaydetmek için ücretsiz bir hesap oluştur.' },
  list: { title: 'Kendi listelerini oluştur', body: 'Yapımları listelere eklemek ve paylaşmak için bir hesap gerekli.' },
  review: { title: 'Sen ne düşünüyorsun?', body: 'Puan vermek, yorum yazmak ve yorumları bildirmek için giriş yapmalısın.' },
  report: { title: 'Bize bildir', body: 'Kurallara aykırı bir içeriği bildirmek için giriş yapmalısın.' },
} as const satisfies Record<string, SignInReason>

let current: SignInReason | null = null
const listeners = new Set<() => void>()
const emit = () => listeners.forEach((listener) => listener())

/** Opens the sign-in prompt over the current page (the guest stays where they are). */
export function promptSignIn(reason: SignInReason) {
  current = reason
  emit()
}

export function dismissSignInPrompt() {
  current = null
  emit()
}

export function useSignInPrompt() {
  return useSyncExternalStore(
    (listener) => {
      listeners.add(listener)
      return () => listeners.delete(listener)
    },
    () => current,
    () => null,
  )
}
