import { SITE } from '../config'

function AppleLogo() {
  return (
    <svg viewBox="0 0 24 24" width="26" height="26" aria-hidden="true">
      <path
        fill="currentColor"
        d="M16.37 12.6c-.02-2.3 1.88-3.4 1.96-3.46-1.07-1.56-2.73-1.78-3.32-1.8-1.41-.14-2.76.83-3.48.83-.72 0-1.82-.81-3-.79-1.54.02-2.97.9-3.76 2.28-1.61 2.78-.41 6.9 1.15 9.16.77 1.1 1.68 2.34 2.87 2.3 1.15-.05 1.59-.75 2.98-.75 1.39 0 1.78.75 3 .72 1.24-.02 2.03-1.12 2.78-2.23.88-1.28 1.24-2.53 1.26-2.59-.03-.01-2.42-.93-2.44-3.67ZM14.1 5.85c.63-.77 1.06-1.83.94-2.9-.91.04-2.02.61-2.67 1.37-.58.67-1.1 1.76-.96 2.8 1.02.08 2.06-.52 2.69-1.27Z"
      />
    </svg>
  )
}

function PlayLogo() {
  return (
    <svg viewBox="0 0 24 24" width="24" height="24" aria-hidden="true">
      <path fill="#34d399" d="M3.6 2.2 13.4 12l-9.8 9.8c-.36-.2-.6-.6-.6-1.07V3.27c0-.47.24-.87.6-1.07Z" />
      <path fill="#60a5fa" d="m16.8 8.6-3.4 3.4-9.8-9.8c.33-.18.75-.2 1.13.02L16.8 8.6Z" />
      <path fill="#f87171" d="m16.8 15.4-12.07 6.98c-.38.22-.8.2-1.13.02l9.8-9.8 3.4 3.4Z" />
      <path fill="#fbbf24" d="m20.4 10.67-3.6-2.07-3.4 3.4 3.4 3.4 3.6-2.07c.94-.54.94-1.92 0-2.66Z" />
    </svg>
  )
}

function StoreButton({ href, logo, small, big }: { href: string; logo: JSX.Element; small: string; big: string }) {
  const soon = !href
  const content = (
    <>
      {logo}
      <span className="store__text">
        <small>{soon ? 'Скоро в' : small}</small>
        <b>{big}</b>
      </span>
    </>
  )
  return soon ? (
    <span className="store store--soon" aria-disabled="true">{content}</span>
  ) : (
    <a className="store" href={href} target="_blank" rel="noopener noreferrer">{content}</a>
  )
}

export default function StoreButtons() {
  return (
    <div className="stores">
      <StoreButton href={SITE.appStoreUrl} logo={<AppleLogo />} small="Загрузите в" big="App Store" />
      <StoreButton href={SITE.googlePlayUrl} logo={<PlayLogo />} small="Доступно в" big="Google Play" />
    </div>
  )
}
