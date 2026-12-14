import type { ReactNode } from 'react'
import Chip3D from './Chip3D'

/** Общая рамка страниц входа и регистрации. */
export default function AuthShell({ title, lead, children, footer }: { title: string; lead?: ReactNode; children: ReactNode; footer?: ReactNode }) {
  return (
    <section className="page auth-page">
      <div className="container">
        <div className="auth-card">
          <div className="auth-card__chips" aria-hidden="true">
            <Chip3D color="red" size={50} stack={3} tilt={55} />
            <Chip3D color="yellow" size={50} stack={5} tilt={55} />
            <Chip3D color="green" size={50} stack={2} tilt={55} />
          </div>
          <h1>{title}</h1>
          {lead && <p className="auth-card__lead">{lead}</p>}
          {children}
        </div>
        {footer && <div className="auth-foot">{footer}</div>}
      </div>
    </section>
  )
}
