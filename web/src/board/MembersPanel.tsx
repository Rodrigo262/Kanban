import { useNavigate } from 'react-router'
import { useMembers } from '../api/queries'
import type { Board } from '../api/types'
import { useSession } from '../auth/useSession'
import { Initials } from '../people/Initials'
import { InlineForm } from './InlineForm'

/** Who can see the board. The owner adds people by email and removes them; members can leave. */
export function MembersPanel({ board }: { board: Board }) {
  const current = useSession()
  const members = useMembers(board.id)
  const navigate = useNavigate()
  const me = current.status === 'signedIn' ? current.user.id : null
  const isOwner = board.role === 'Owner'

  return (
    <aside aria-labelledby="members-heading" className="mb-8 w-full lg:w-80">
      <header className="mb-3 border-b-2 border-ink pb-1">
        <h2 id="members-heading" className="font-condensed text-2xl leading-none font-extrabold">
          People
        </h2>
      </header>
      <ul className="space-y-2">
        {board.members.map((member) => {
          const isMe = member.userId === me
          const canRemove = isOwner ? !isMe : isMe
          return (
            <li key={member.userId} className="flex items-center gap-2.5 text-sm">
              <Initials name={member.displayName} />
              <span className="min-w-0 flex-1">
                <span className="block truncate font-medium">
                  {member.displayName}
                  {isMe ? <span className="font-normal text-ink-soft"> (you)</span> : null}
                </span>
                <span className="block truncate text-ink-soft">
                  {member.role === 'Owner' ? 'Owner' : member.email}
                </span>
              </span>
              {canRemove ? (
                <button
                  type="button"
                  disabled={members.remove.isPending}
                  onClick={async () => {
                    await members.remove.mutateAsync(member.userId)
                    if (isMe) await navigate('/')
                  }}
                  className="text-ink-soft underline underline-offset-2 hover:text-rule-red"
                  aria-label={isMe ? 'Leave the board' : `Remove ${member.displayName}`}
                >
                  {isMe ? 'Leave' : 'Remove'}
                </button>
              ) : null}
            </li>
          )
        })}
      </ul>
      {members.remove.isError ? (
        <p role="alert" className="mt-2 text-sm text-rule-red">
          {members.remove.error.message}
        </p>
      ) : null}
      {isOwner ? (
        <div className="mt-3">
          <InlineForm
            openLabel="Add a person"
            submitLabel="Add"
            inputLabel="Email of the person to add"
            placeholder="name@example.com"
            onSubmit={(email) => members.add.mutateAsync(email)}
          />
        </div>
      ) : null}
    </aside>
  )
}
