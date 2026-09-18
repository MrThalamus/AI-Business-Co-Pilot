'use client';

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  Check,
  ChevronDown,
  Clock3,
  Image as ImageIcon,
  MessageCircle,
  Plus,
  RefreshCw,
  Send,
  Sparkles,
  Trash2,
  Upload,
} from 'lucide-react';
import { useEffect, useState } from 'react';
import { LanguageSelect } from '@/components/LanguageSelect';
import { UsageMeter } from '@/components/UI';
import { ApiError } from '@/lib/api/client';
import * as postsApi from '@/lib/api/posts';
import * as productsApi from '@/lib/api/products';
import * as usageApi from '@/lib/api/usage';
import { useAuth } from '@/lib/auth/AuthProvider';
import { PostStatus, type AiLanguage, type PostResponse } from '@/types/api';

// Real backend capability, not a UI simplification: Post.Platform is always set to Facebook —
// there is no Instagram publishing path implemented (see PostService/GraphPagePublisher), so the
// mockup's Facebook/Instagram multi-select was fiction. Nothing here offers a platform choice.

export default function MarketingPage() {
  const queryClient = useQueryClient();
  const { business } = useAuth();
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [captionLanguage, setCaptionLanguage] = useState<AiLanguage>(business?.preferredLanguage ?? 'banglish');
  const [captionDraft, setCaptionDraft] = useState('');
  const [editing, setEditing] = useState(false);
  const [isCreating, setIsCreating] = useState(false);
  const [newProductId, setNewProductId] = useState('');
  const [newPhoto, setNewPhoto] = useState<File | null>(null);
  const [createError, setCreateError] = useState<string | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const [imageUrl, setImageUrl] = useState<string | null>(null);

  const postsQuery = useQuery({
    queryKey: ['posts'],
    queryFn: () => postsApi.listPosts({ page: 1, pageSize: 50 }),
  });

  const productsQuery = useQuery({
    queryKey: ['products'],
    queryFn: () => productsApi.listProducts({ page: 1, pageSize: 50 }),
  });

  const usageQuery = useQuery({
    queryKey: ['usage-summary'],
    queryFn: usageApi.getSummary,
  });

  const posts = postsQuery.data?.items ?? [];
  const products = productsQuery.data?.items ?? [];
  // Falls back to the first post when nothing is explicitly selected yet — no separate "default
  // selection" effect needed, this is just what "selected" means when selectedId is still null.
  const selected = posts.find((p) => p.id === selectedId) ?? posts[0] ?? null;

  // Resets the caption editor whenever the selected post changes. Done during render (React's
  // documented pattern for "adjusting state when a prop/id changes") rather than in an effect —
  // it re-renders immediately with the correct draft instead of flashing the previous post's
  // caption for a frame first.
  const [syncedPostId, setSyncedPostId] = useState<string | null>(null);

  if (selected && selected.id !== syncedPostId) {
    setSyncedPostId(selected.id);
    setCaptionDraft(selected.finalCaption ?? selected.generatedCaption ?? '');
    setEditing(false);
    setActionError(null);
  }

  // Fetch the actual image bytes through the authenticated endpoint (no public static hosting) —
  // refined if the pipeline produced one, otherwise the raw upload. Genuinely async, so this one
  // stays an effect; the "no selection" case is folded into the same guard rather than a separate
  // synchronous setState at the top of the effect body.
  useEffect(() => {
    if (!selected) {
      return;
    }

    let cancelled = false;
    let objectUrl: string | null = null;

    postsApi
      .getPostImage(selected.id, selected.imageWasRefined ? 'refined' : 'raw')
      .then((blob) => {
        if (cancelled) return;
        objectUrl = URL.createObjectURL(blob);
        setImageUrl(objectUrl);
      })
      .catch(() => {
        if (!cancelled) setImageUrl(null);
      });

    return () => {
      cancelled = true;
      if (objectUrl) URL.revokeObjectURL(objectUrl);
    };
  }, [selected]);

  const createMutation = useMutation({
    mutationFn: () => {
      if (!newPhoto) throw new Error('Choose a photo first.');
      return postsApi.uploadPost(newPhoto, newProductId || undefined);
    },
    onSuccess: (post) => {
      queryClient.invalidateQueries({ queryKey: ['posts'] });
      setSelectedId(post.id);
      setIsCreating(false);
      setNewPhoto(null);
      setNewProductId('');
      setCreateError(null);
    },
    onError: (err) => {
      setCreateError(err instanceof ApiError ? err.message : 'Could not upload the photo.');
    },
  });

  // There is no backend endpoint to swap the image on an existing post — POST /api/posts always
  // creates a new one. "Replace photo" is honestly a delete-and-recreate under the hood: safe for
  // anything not yet Published (DeleteAsync itself refuses to touch a live post), which is exactly
  // when replacing the photo still makes sense anyway.
  const replacePhotoMutation = useMutation({
    mutationFn: async (file: File) => {
      if (!selected) throw new Error('No post selected.');
      await postsApi.deletePost(selected.id);
      return postsApi.uploadPost(file, selected.productId ?? undefined);
    },
    onSuccess: (post) => {
      queryClient.invalidateQueries({ queryKey: ['posts'] });
      setSelectedId(post.id);
      setActionError(null);
    },
    onError: (err) => {
      setActionError(err instanceof ApiError ? err.message : 'Could not replace the photo.');
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => postsApi.deletePost(id),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['posts'] });
      setSelectedId(null);
      setActionError(null);
    },
    onError: (err) => {
      setActionError(err instanceof ApiError ? err.message : 'Could not delete this post.');
    },
  });

  const generateMutation = useMutation({
    mutationFn: () => postsApi.generateCaption(selected!.id, { language: captionLanguage }),
    onSuccess: (post) => {
      queryClient.invalidateQueries({ queryKey: ['posts'] });
      queryClient.invalidateQueries({ queryKey: ['usage-summary'] });
      setCaptionDraft(post.generatedCaption ?? '');
      setActionError(null);
    },
    onError: (err) => {
      setActionError(err instanceof ApiError ? err.message : 'Caption generation failed.');
    },
  });

  const approveMutation = useMutation({
    mutationFn: () => postsApi.approvePost(selected!.id, { editedCaption: captionDraft }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['posts'] });
      setActionError(null);
    },
    onError: (err) => {
      setActionError(err instanceof ApiError ? err.message : 'Could not approve this post.');
    },
  });

  const publishMutation = useMutation({
    mutationFn: () => postsApi.publishPost(selected!.id),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['posts'] });
      setActionError(null);
    },
    onError: (err) => {
      setActionError(err instanceof ApiError ? err.message : 'Publishing failed.');
    },
  });

  const draftCount = posts.filter((p) => p.status === PostStatus.Draft).length;
  const approvalCount = posts.filter((p) => p.status === PostStatus.AwaitingApproval).length;
  const publishedCount = posts.filter((p) => p.status === PostStatus.Published).length;

  return (
    <div className="space-y-5">
      <section className="rounded-2xl border border-[#e6e8f0] bg-white p-5">
        <div className="flex flex-col gap-5 lg:flex-row lg:items-center lg:justify-between">
          <div className="flex items-center gap-2">
            <div className="grid h-10 w-10 place-items-center rounded-xl bg-[#f0f0ff] text-[#5557d9]">
              <Sparkles size={18} />
            </div>
            <div>
              <h2 className="text-sm font-bold text-[#1d2232]">Product Marketing</h2>
              <p className="mt-1 text-[10px] text-[#8a92a4]">
                Create, review and publish AI-assisted product content — for real, against your connected Page.
              </p>
            </div>
          </div>
          <div className="flex flex-wrap gap-2">
            <Metric label="Drafts" value={String(draftCount)} />
            <Metric label="Needs approval" value={String(approvalCount)} danger={approvalCount > 0} />
            <Metric label="Published" value={String(publishedCount)} />
          </div>
        </div>
      </section>

      <section className="grid min-h-[720px] overflow-hidden rounded-2xl border border-[#e6e8f0] bg-white xl:grid-cols-[290px_1fr] 2xl:grid-cols-[290px_1fr_275px]">
        {/* LEFT — pipeline */}
        <aside className="border-b border-[#e8eaf0] xl:border-b-0 xl:border-r">
          <div className="flex items-center justify-between border-b border-[#eef0f4] px-4 py-4">
            <div>
              <p className="text-xs font-bold text-[#272c3c]">Content pipeline</p>
              <p className="mt-0.5 text-[9px] text-[#969eae]">{posts.length} posts</p>
            </div>
            <button
              className="grid h-8 w-8 place-items-center rounded-lg bg-[#5b5ce2] text-white hover:bg-[#4f51d8]"
              onClick={() => setIsCreating(true)}
              aria-label="New post"
            >
              <Plus size={15} />
            </button>
          </div>

          <div className="max-h-[680px] overflow-y-auto">
            {postsQuery.isLoading && <p className="p-4 text-[10px] text-[#969eae]">Loading…</p>}
            {!postsQuery.isLoading && posts.length === 0 && (
              <p className="p-4 text-[10px] text-[#969eae]">No posts yet. Click + to upload a photo.</p>
            )}
            {posts.map((item) => (
              <div
                key={item.id}
                role="button"
                tabIndex={0}
                onClick={() => setSelectedId(item.id)}
                onKeyDown={(e) => e.key === 'Enter' && setSelectedId(item.id)}
                className={`group relative w-full border-b border-[#eef0f4] px-4 py-4 text-left transition cursor-pointer ${
                  selected?.id === item.id ? 'bg-[#fafaff] shadow-[inset_3px_0_#5b5ce2]' : 'hover:bg-[#fafbfc]'
                }`}
              >
                <div className="flex gap-3">
                  <div className="grid h-11 w-11 shrink-0 place-items-center rounded-xl bg-[#eef0f5] text-[#8a92a4]">
                    <ImageIcon size={17} />
                  </div>
                  <div className="min-w-0 flex-1 pr-6">
                    <p className="truncate text-xs font-bold text-[#292e3e]">
                      {item.productName ?? 'Untitled product'}
                    </p>
                    <p className="mt-1 line-clamp-2 text-[9px] leading-4 text-[#8a92a4]">
                      {item.finalCaption ?? item.generatedCaption ?? 'No caption yet'}
                    </p>
                    <div className="mt-2">
                      <StatusBadge status={item.status} />
                    </div>
                  </div>
                </div>
                <button
                  type="button"
                  title="Delete post"
                  aria-label="Delete post"
                  onClick={(e) => {
                    e.stopPropagation();
                    if (window.confirm('Delete this post permanently? This cannot be undone.')) {
                      deleteMutation.mutate(item.id);
                    }
                  }}
                  disabled={deleteMutation.isPending}
                  className="absolute right-3 top-4 rounded-lg p-1.5 text-[#b7bcc9] opacity-0 hover:bg-[#fff0ef] hover:text-[#d65353] group-hover:opacity-100 disabled:cursor-not-allowed disabled:opacity-40"
                >
                  <Trash2 size={13} />
                </button>
              </div>
            ))}
          </div>
        </aside>

        {/* CENTER — editor */}
        <main className="min-w-0 bg-[#f8f9fb]">
          {!selected ? (
            <div className="flex h-full items-center justify-center p-10 text-center text-[11px] text-[#8a92a4]">
              Upload a product photo to start.
            </div>
          ) : (
            <>
              <div className="flex flex-col gap-3 border-b border-[#e8eaf0] bg-white px-5 py-4 sm:flex-row sm:items-center sm:justify-between">
                <div>
                  <h3 className="text-sm font-bold text-[#252a3a]">Content editor</h3>
                  <p className="mt-1 text-[9px] text-[#939bab]">Review before anything is published.</p>
                </div>
                <div className="flex flex-wrap items-center gap-2">
                  <LanguageSelect
                    value={captionLanguage}
                    onChange={setCaptionLanguage}
                    className="rounded-lg border border-[#dfe2e9] bg-white px-2 py-2 text-[10px] font-bold text-[#596276] outline-none focus:border-[#bfc1f1]"
                  />
                  <button
                    onClick={() => generateMutation.mutate()}
                    disabled={generateMutation.isPending}
                    className="inline-flex items-center gap-2 rounded-lg border border-[#dfe2e9] bg-white px-3 py-2 text-[10px] font-bold text-[#596276] hover:bg-[#f7f8fa] disabled:opacity-50"
                  >
                    <RefreshCw size={13} className={generateMutation.isPending ? 'animate-spin' : ''} />
                    {generateMutation.isPending ? 'Generating…' : 'Generate with AI'}
                  </button>
                  <button
                    onClick={() => setEditing((v) => !v)}
                    className="inline-flex items-center gap-2 rounded-lg bg-[#5b5ce2] px-3 py-2 text-[10px] font-bold text-white hover:bg-[#4f51d8]"
                  >
                    {editing ? 'Done editing' : 'Edit'}
                  </button>
                </div>
              </div>

              <div className="space-y-5 p-5">
                {actionError && (
                  <div className="rounded-xl border border-[#f3d6da] bg-[#fff4f5] p-3 text-[10px] text-[#a53b49]">
                    {actionError}
                  </div>
                )}

                {usageQuery.data && (
                  <div className="rounded-xl border border-[#e5e7ee] bg-white p-3">
                    <UsageMeter
                      label="AI generations"
                      used={usageQuery.data.marketingGenerates.used}
                      limit={usageQuery.data.marketingGenerates.limit}
                    />
                  </div>
                )}

                <div className="grid gap-5 2xl:grid-cols-[.85fr_1.15fr]">
                  <div className="rounded-2xl border border-[#e5e7ee] bg-white p-4">
                    <p className="mb-3 text-[9px] font-bold uppercase tracking-[0.1em] text-[#9aa1b0]">
                      Product visual {selected.imageWasRefined ? '(AI refined)' : '(raw upload)'}
                    </p>
                    <div className="relative flex aspect-[4/5] items-center justify-center overflow-hidden rounded-xl bg-[#f1f2f6]">
                      {imageUrl ? (
                        // eslint-disable-next-line @next/next/no-img-element
                        <img src={imageUrl} alt={selected.productName ?? 'Product'} className="h-full w-full object-cover" />
                      ) : (
                        <ImageIcon size={30} className="text-[#c2c6d1]" />
                      )}
                    </div>
                    {selected.status !== PostStatus.Published && (
                      <label className="mt-3 flex w-full cursor-pointer items-center justify-center gap-2 rounded-lg border border-dashed border-[#d8dbe4] py-2.5 text-[9px] font-bold text-[#7e8798] hover:bg-[#fafbfc]">
                        <Upload size={12} />
                        {replacePhotoMutation.isPending ? 'Replacing…' : 'Replace product photo'}
                        <input
                          type="file"
                          accept="image/jpeg,image/png,image/webp"
                          className="hidden"
                          disabled={replacePhotoMutation.isPending}
                          onChange={(e) => {
                            const file = e.target.files?.[0];
                            if (file) replacePhotoMutation.mutate(file);
                            e.target.value = '';
                          }}
                        />
                      </label>
                    )}
                  </div>

                  <div className="rounded-2xl border border-[#e5e7ee] bg-white p-4">
                    <p className="text-[9px] font-bold uppercase tracking-[0.1em] text-[#9aa1b0]">AI caption</p>
                    <div className="mt-4">
                      {editing ? (
                        <textarea
                          value={captionDraft}
                          onChange={(e) => setCaptionDraft(e.target.value)}
                          rows={9}
                          className="w-full resize-none rounded-xl border border-[#dfe2e9] bg-[#fafbfc] p-4 text-[11px] leading-6 text-[#4f586b] outline-none focus:border-[#bfc1f1]"
                        />
                      ) : (
                        <div className="min-h-[220px] rounded-xl border border-[#eef0f4] bg-[#fafbfc] p-4">
                          <p className="text-[11px] leading-6 text-[#4f586b]">
                            {captionDraft || 'Generate a caption to get started.'}
                          </p>
                        </div>
                      )}
                    </div>
                    {editing && (
                      <p className="mt-2 text-[9px] text-[#8a92a4]">
                        Your edits are saved when you click &quot;Approve content&quot; — editing alone doesn&apos;t save.
                      </p>
                    )}
                    <div className="mt-4 flex items-center gap-1.5 rounded-full bg-[#eef3ff] px-2.5 py-1 w-fit">
                      <MessageCircle size={9} className="text-[#4f73d9]" />
                      <span className="text-[8px] font-bold text-[#4f73d9]">Facebook</span>
                    </div>
                  </div>
                </div>
              </div>
            </>
          )}
        </main>

        {/* RIGHT — publishing */}
        {selected && (
          <aside className="w-full shrink-0 border-t border-[#e8eaf0] bg-white 2xl:w-[275px] 2xl:border-l 2xl:border-t-0">
            <div className="border-b border-[#e8eaf0] p-5">
              <p className="text-[9px] font-bold uppercase tracking-[0.12em] text-[#9aa1b0]">Publishing</p>
              <h3 className="mt-1 text-sm font-bold text-[#252a3a]">Final review</h3>
              <p className="mt-1 text-[9px] leading-4 text-[#929aaa]">Nothing is published without approval.</p>
            </div>

            <div className="space-y-5 p-5">
              <div>
                <p className="mb-2 text-[9px] font-bold uppercase tracking-[0.1em] text-[#9aa1b0]">Status</p>
                <div className="rounded-xl border border-[#e8eaf0] p-3">
                  <div className="flex items-center gap-2">
                    <StatusIcon status={selected.status} />
                    <p className="text-[10px] font-bold text-[#303649]">{statusLabel(selected.status)}</p>
                  </div>
                  {selected.failureReason && (
                    <p className="mt-2 text-[9px] text-[#c53d4f]">{selected.failureReason}</p>
                  )}
                  {selected.externalPostId && (
                    <p className="mt-2 text-[9px] text-[#1b9b61]">Live post id: {selected.externalPostId}</p>
                  )}
                </div>
              </div>

              <div>
                <p className="mb-2 text-[9px] font-bold uppercase tracking-[0.1em] text-[#9aa1b0]">Actions</p>
                <div className="space-y-2">
                  <button
                    onClick={() => approveMutation.mutate()}
                    disabled={approveMutation.isPending || selected.status !== PostStatus.AwaitingApproval}
                    className="flex w-full items-center justify-center gap-2 rounded-xl bg-[#5b5ce2] px-3 py-2.5 text-[10px] font-bold text-white hover:bg-[#4f51d8] disabled:cursor-not-allowed disabled:opacity-40"
                  >
                    <Check size={13} />
                    {approveMutation.isPending ? 'Approving…' : 'Approve content'}
                  </button>
                  {selected.status === PostStatus.Draft && (
                    <p className="text-[9px] text-[#929aaa]">
                      Generate a caption first — you can still rewrite it afterward, but a post
                      only becomes approvable once it has one.
                    </p>
                  )}

                  <button
                    onClick={() => publishMutation.mutate()}
                    disabled={
                      publishMutation.isPending ||
                      selected.status !== PostStatus.Approved
                    }
                    className="flex w-full items-center justify-center gap-2 rounded-xl border border-[#dfe2e9] bg-white px-3 py-2.5 text-[10px] font-bold text-[#687286] hover:bg-[#f7f8fa] disabled:cursor-not-allowed disabled:opacity-40"
                  >
                    <Send size={13} />
                    {publishMutation.isPending ? 'Publishing…' : 'Publish now'}
                  </button>
                </div>
              </div>

              <div className="rounded-xl bg-[#f8f9fb] p-3">
                <div className="flex items-start gap-2">
                  <Sparkles size={13} className="mt-0.5 shrink-0 text-[#5557d9]" />
                  <p className="text-[9px] leading-4 text-[#7d8698]">
                    Publish now sends this post to your real, connected Facebook Page. Approve first — this is
                    an owner-controlled action, not automatic.
                  </p>
                </div>
              </div>
            </div>
          </aside>
        )}
      </section>

      {selected?.status === PostStatus.Published && (
        <div className="rounded-2xl border border-[#ccebdc] bg-[#f3fbf6] p-4">
          <div className="flex items-center gap-3">
            <div className="grid h-9 w-9 place-items-center rounded-xl bg-[#e0f5e9] text-[#1b9b61]">
              <Check size={17} />
            </div>
            <div>
              <p className="text-[10px] font-bold text-[#28543d]">Published to your real Facebook Page.</p>
              <p className="mt-1 text-[9px] text-[#6d8878]">
                {selected.publishedAtUtc ? new Date(selected.publishedAtUtc).toLocaleString() : ''}
              </p>
            </div>
          </div>
        </div>
      )}

      {isCreating && (
        <NewPostModal
          products={products.map((p) => ({ id: p.id, name: p.name }))}
          productId={newProductId}
          onProductIdChange={setNewProductId}
          onFileChange={setNewPhoto}
          file={newPhoto}
          error={createError}
          isSubmitting={createMutation.isPending}
          onCancel={() => {
            setIsCreating(false);
            setCreateError(null);
          }}
          onSubmit={() => createMutation.mutate()}
        />
      )}
    </div>
  );
}

function StatusIcon({ status }: { status: PostStatus }) {
  switch (status) {
    case PostStatus.Approved:
    case PostStatus.Published:
      return (
        <div className="grid h-7 w-7 place-items-center rounded-lg bg-[#edf8f2] text-[#1b9b61]">
          <Check size={14} />
        </div>
      );
    case PostStatus.Rejected:
    case PostStatus.PublishFailed:
      return (
        <div className="grid h-7 w-7 place-items-center rounded-lg bg-[#fff0f2] text-[#c53d4f]">
          <Clock3 size={14} />
        </div>
      );
    default:
      return (
        <div className="grid h-7 w-7 place-items-center rounded-lg bg-[#fff7e8] text-[#b97809]">
          <Clock3 size={14} />
        </div>
      );
  }
}

function statusLabel(status: PostStatus): string {
  switch (status) {
    case PostStatus.Draft:
      return 'Draft';
    case PostStatus.AwaitingApproval:
      return 'Waiting for approval';
    case PostStatus.Approved:
      return 'Approved — ready to publish';
    case PostStatus.Published:
      return 'Published';
    case PostStatus.Rejected:
      return 'Rejected';
    case PostStatus.PublishFailed:
      return 'Publish failed';
    default:
      return 'Unknown';
  }
}

function Metric({ label, value, danger = false }: { label: string; value: string; danger?: boolean }) {
  return (
    <div className={`rounded-xl px-3 py-2 ${danger ? 'bg-[#fff0ef]' : 'bg-[#f7f8fa]'}`}>
      <p className="text-[8px] text-[#8991a3]">{label}</p>
      <p className={`mt-0.5 text-sm font-bold ${danger ? 'text-[#d65353]' : 'text-[#303649]'}`}>{value}</p>
    </div>
  );
}

function StatusBadge({ status }: { status: PostStatus }) {
  const config: Record<PostStatus, string> = {
    [PostStatus.Draft]: 'bg-[#f3f4f7] text-[#737c8f]',
    [PostStatus.AwaitingApproval]: 'bg-[#fff7e8] text-[#b97809]',
    [PostStatus.Approved]: 'bg-[#edf8f2] text-[#1b9b61]',
    [PostStatus.Published]: 'bg-[#eef3ff] text-[#4f73d9]',
    [PostStatus.Rejected]: 'bg-[#fff0f2] text-[#c53d4f]',
    [PostStatus.PublishFailed]: 'bg-[#fff0f2] text-[#c53d4f]',
  };

  return <span className={`rounded-full px-2 py-0.5 text-[8px] font-bold ${config[status]}`}>{statusLabel(status)}</span>;
}

function NewPostModal({
  products,
  productId,
  onProductIdChange,
  file,
  onFileChange,
  error,
  isSubmitting,
  onCancel,
  onSubmit,
}: {
  products: { id: string; name: string }[];
  productId: string;
  onProductIdChange: (id: string) => void;
  file: File | null;
  onFileChange: (file: File | null) => void;
  error: string | null;
  isSubmitting: boolean;
  onCancel: () => void;
  onSubmit: () => void;
}) {
  return (
    <div
      className="fixed inset-0 z-30 flex items-center justify-center bg-black/40 p-4"
      onClick={onCancel}
    >
      <div
        className="w-full max-w-md rounded-2xl bg-white p-5"
        onClick={(e) => e.stopPropagation()}
      >
        <h3 className="text-sm font-bold text-[#252a3a]">Upload a product photo</h3>
        <p className="mt-1 text-[10px] text-[#8a92a4]">JPEG, PNG or WebP, up to 10MB.</p>

        <div className="mt-4">
          <label className="mb-1.5 block text-[9px] font-bold uppercase tracking-[0.08em] text-[#9aa1b0]">
            Product (optional)
          </label>
          <div className="relative">
            <select
              value={productId}
              onChange={(e) => onProductIdChange(e.target.value)}
              className="w-full appearance-none rounded-lg border border-[#e0e3e9] bg-white py-2 pl-3 pr-8 text-[11px] font-semibold text-[#596276] outline-none focus:border-[#bfc1f1]"
            >
              <option value="">No product</option>
              {products.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.name}
                </option>
              ))}
            </select>
            <ChevronDown size={12} className="pointer-events-none absolute right-2.5 top-2.5 text-[#929aaa]" />
          </div>
          {products.length === 0 && (
            <p className="mt-1 text-[9px] text-[#b97809]">No products yet — add one on the Products page first.</p>
          )}
        </div>

        <div className="mt-4">
          <label className="mb-1.5 block text-[9px] font-bold uppercase tracking-[0.08em] text-[#9aa1b0]">
            Photo
          </label>
          <label className="flex cursor-pointer items-center justify-center gap-2 rounded-lg border border-dashed border-[#d8dbe4] py-6 text-[10px] font-bold text-[#7e8798] hover:bg-[#fafbfc]">
            <Upload size={14} />
            {file ? file.name : 'Choose a file'}
            <input
              type="file"
              accept="image/jpeg,image/png,image/webp"
              className="hidden"
              onChange={(e) => onFileChange(e.target.files?.[0] ?? null)}
            />
          </label>
        </div>

        {error && <div className="mt-3 rounded-lg border border-[#f3d6da] bg-[#fff4f5] p-2 text-[10px] text-[#a53b49]">{error}</div>}

        <div className="mt-5 flex justify-end gap-2">
          <button onClick={onCancel} className="rounded-lg border border-[#dfe2e9] px-3 py-2 text-[10px] font-bold text-[#687286] hover:bg-[#f7f8fa]">
            Cancel
          </button>
          <button
            onClick={onSubmit}
            disabled={!file || isSubmitting}
            className="rounded-lg bg-[#5b5ce2] px-3 py-2 text-[10px] font-bold text-white hover:bg-[#4f51d8] disabled:cursor-not-allowed disabled:opacity-50"
          >
            {isSubmitting ? 'Uploading…' : 'Upload'}
          </button>
        </div>
      </div>
    </div>
  );
}
