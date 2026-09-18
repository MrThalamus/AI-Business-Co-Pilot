// Hand-written mirror of the backend's DTOs (backend/src/Dordam.Api/Controllers, .../Dtos).
// The API surface is small and fixed, so this is faster to keep in sync by hand than standing up
// an OpenAPI codegen pipeline for a hackathon-scale project — see the frontend build plan.

// --- enums (numeric, matches System.Text.Json's default enum serialization) ---

export enum StockStatus {
  InStock = 0,
  OutOfStock = 1,
  Discontinued = 2,
}

export enum PostStatus {
  Draft = 0,
  AwaitingApproval = 1,
  Approved = 2,
  Published = 3,
  Rejected = 4,
  PublishFailed = 5,
}

export enum SocialPlatform {
  Facebook = 0,
  Instagram = 1,
  WhatsApp = 2,
}

export enum ConversationStatus {
  Open = 0,
  AwaitingOwner = 1,
  Escalated = 2,
  Closed = 3,
}

export enum MessageDirection {
  Inbound = 0,
  Outbound = 1,
}

export enum MessageAuthor {
  Customer = 0,
  Ai = 1,
  Owner = 2,
  System = 3,
}

export enum CommentIntent {
  Unclassified = 0,
  Price = 1,
  Availability = 2,
  Delivery = 3,
  OrderRequest = 4,
  Complaint = 5,
  Ambiguous = 6,
  Other = 7,
}

export enum CommentStatus {
  Received = 0,
  AutoReplied = 1,
  FlaggedForOwner = 2,
  OwnerReplied = 3,
  Ignored = 4,
}

export enum NegotiationStatus {
  Active = 0,
  AgreedWithinBounds = 1,
  EscalatedBelowFloor = 2,
  OwnerApproved = 3,
  OwnerRejected = 4,
  Abandoned = 5,
  /** Offer clears the floor and a confirmation is drafted, but nobody has sent it yet. */
  PendingAcceptance = 6,
}

// --- shared shapes ---

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasNextPage: boolean;
}

export interface ProblemDetails {
  status?: number;
  title?: string;
  detail?: string;
  type?: string;
  instance?: string;
}

// --- auth ---

export interface RegisterRequest {
  email: string;
  password: string;
  ownerName: string;
  businessName: string;
  phoneNumber?: string | null;
}

export interface LoginRequest {
  email: string;
  password: string;
}

/** What the frontend sends after Google Identity Services signs the owner in client-side. */
export interface GoogleSignInRequest {
  idToken: string;
}

/** The token from the link in a verification email. */
export interface VerifyEmailRequest {
  token: string;
}

export interface VerifyEmailResponse {
  email: string;
}

/** Asks for a fresh verification link — the register form's email, not a signed-in call. */
export interface ResendVerificationEmailRequest {
  email: string;
}

export interface ResendVerificationEmailResponse {
  message: string;
}

export type AiLanguage = 'bangla' | 'banglish' | 'english';

export interface BusinessProfileResponse {
  id: string;
  email: string;
  ownerName: string;
  businessName: string;
  phoneNumber: string | null;
  /** True once Google has vouched for this email, or email/password verification has completed. */
  isEmailVerified: boolean;
  /** False for a Google-only account that has never set a password. */
  hasPassword: boolean;
  negotiationEnabled: boolean;
  commentAutoReplyEnabled: boolean;
  dmAutoReplyEnabled: boolean;
  /** 0-1 — the confidence a DM draft must clear to auto-send when the switch above is on. */
  dmAutoReplyConfidenceThreshold: number;
  facebookConnected: boolean;
  facebookPageName: string | null;
  styleCalibrated: boolean;
  preferredLanguage: AiLanguage;
  role: 'Owner' | 'Admin';
  /** "Free" or "Pro" — Restock and Price Negotiation are Pro-only in their entirety. */
  planTier: 'Free' | 'Pro';
}

// --- usage ---

export interface FeatureUsageResponse {
  used: number;
  /** Null means unlimited — Pro tier. */
  limit: number | null;
}

export interface UsageSummaryResponse {
  planTier: 'Free' | 'Pro';
  marketingGenerates: FeatureUsageResponse;
  inboxDrafts: FeatureUsageResponse;
  commentClassifications: FeatureUsageResponse;
}

export interface UpdatePreferredLanguageRequest {
  preferredLanguage: AiLanguage;
}

/** Turns DM auto-send on/off and sets the confidence bar it has to clear, 0-1. */
export interface UpdateDmAutoReplySettingsRequest {
  enabled: boolean;
  confidenceThreshold: number;
}

export interface AuthResponse {
  accessToken: string;
  expiresAtUtc: string;
  business: BusinessProfileResponse;
}

// --- products ---

export interface ProductResponse {
  id: string;
  name: string;
  description: string | null;
  sku: string | null;
  primaryImageUrl: string | null;
  price: number;
  priceFloor: number | null;
  maxDiscountPercent: number | null;
  negotiationEnabled: boolean;
  effectiveFloor: number | null;
  stockQuantity: number;
  stockStatus: StockStatus;
  lastRestockedAtUtc: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface CreateProductRequest {
  name: string;
  description?: string | null;
  sku?: string | null;
  primaryImageUrl?: string | null;
  price: number;
  priceFloor?: number | null;
  maxDiscountPercent?: number | null;
  negotiationEnabled: boolean;
  stockQuantity: number;
  stockStatus?: StockStatus;
}

export interface UpdateProductRequest {
  name: string;
  description?: string | null;
  sku?: string | null;
  primaryImageUrl?: string | null;
  price: number;
  priceFloor?: number | null;
  maxDiscountPercent?: number | null;
  negotiationEnabled: boolean;
}

export interface UpdateStockRequest {
  stockQuantity: number;
  stockStatus: StockStatus;
}

// --- marketing / posts ---

export interface PostResponse {
  id: string;
  productId: string | null;
  productName: string | null;
  rawImageUrl: string;
  refinedImageUrl: string | null;
  imageWasRefined: boolean;
  generatedCaption: string | null;
  finalCaption: string | null;
  status: PostStatus;
  platform: SocialPlatform;
  approvedAtUtc: string | null;
  publishedAtUtc: string | null;
  externalPostId: string | null;
  failureReason: string | null;
  commentAutoReplyEnabled: boolean;
  commentAutoReplyInstructions: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface GenerateCaptionRequest {
  language?: AiLanguage | null;
}

export interface ApprovePostRequest {
  editedCaption?: string | null;
}

export interface RejectPostRequest {
  reason?: string | null;
}

export interface SetCommentAutoReplyRequest {
  enabled: boolean;
  instructions?: string | null;
}

// --- integrations / facebook ---

export interface ConnectUrlResponse {
  authorizationUrl: string;
  expiresAtUtc: string;
}

export interface FacebookPageOption {
  id: string;
  name: string;
  canPublish: boolean;
  alreadyConnectedElsewhere: boolean;
}

export interface FacebookPagesResponse {
  pages: FacebookPageOption[];
  expiresAtUtc: string;
}

export interface FacebookConnectionStatusResponse {
  connected: boolean;
  pageId: string | null;
  pageName: string | null;
  tokenIsValid: boolean;
  connectedAtUtc: string | null;
  pendingSelection: boolean;
  pendingExpiresAtUtc: string | null;
}

export interface FacebookWebhookStatusResponse {
  connected: boolean;
  reachable: boolean;
  subscribedFields: string[];
  messagesSubscribed: boolean;
  feedSubscribed: boolean;
}

// --- inbox ---

export interface ConversationResponse {
  id: string;
  platform: SocialPlatform;
  customerName: string | null;
  productId: string | null;
  productName: string | null;
  status: ConversationStatus;
  requiresOwnerAttention: boolean;
  escalationReason: string | null;
  suggestedReply: string | null;
  draftConfidence: number | null;
  draftGeneratedAtUtc: string | null;
  lastInboundMessageText: string | null;
  lastMessageAtUtc: string | null;
  createdAtUtc: string;
}

export interface MessageResponse {
  id: string;
  direction: MessageDirection;
  author: MessageAuthor;
  text: string;
  isAiGenerated: boolean;
  sentAtUtc: string;
}

export interface ConversationDetailResponse {
  conversation: ConversationResponse;
  messages: MessageResponse[];
}

export interface SendReplyRequest {
  text: string;
}

export interface GenerateDraftRequest {
  language?: AiLanguage | null;
}

export interface SetCustomerNameRequest {
  name: string | null;
}

// --- comments ---

export interface CommentResponse {
  id: string;
  postId: string;
  productId: string | null;
  productName: string | null;
  authorName: string | null;
  text: string;
  intent: CommentIntent;
  status: CommentStatus;
  intentConfidence: number | null;
  suggestedReply: string | null;
  sentReply: string | null;
  wasAutoReplied: boolean;
  receivedAtUtc: string;
  repliedAtUtc: string | null;
}

export interface PostCommentReplyRequest {
  text: string;
}

export interface ReclassifyCommentRequest {
  language?: AiLanguage | null;
}

// --- restock ---

export interface WaitlistEntryResponse {
  id: string;
  platform: SocialPlatform;
  customerName: string | null;
  inquiredAtUtc: string;
  hasBeenNotified: boolean;
}

export interface PendingRestockResponse {
  productId: string;
  productName: string;
  pendingCount: number;
}

export interface NotifyResultResponse {
  sent: number;
  failed: number;
}

// --- style calibration ---

export interface CalibrationQuestion {
  prompt: string;
}

export interface CalibrationAnswer {
  prompt: string;
  answer: string;
  language?: string | null;
}

export interface SubmitCalibrationRequest {
  answers: CalibrationAnswer[];
}

export interface CalibrationStatusResponse {
  calibratedAtUtc: string | null;
  sampleCount: number;
}

// --- negotiations ---

export interface NegotiationResponse {
  id: string;
  productId: string;
  productName: string;
  conversationId: string | null;
  customerExternalId: string;
  listedPrice: number;
  /** The floor actually enforced (the snapshot taken when negotiation opened), not the product's current live floor. */
  floor: number;
  customerOfferPrice: number | null;
  aiCounterOfferPrice: number | null;
  agreedPrice: number | null;
  roundCount: number;
  status: NegotiationStatus;
  escalatedAtUtc: string | null;
  ownerDecidedAtUtc: string | null;
  createdAtUtc: string;
}

export interface ApproveNegotiationRequest {
  finalPrice?: number | null;
  language?: AiLanguage | null;
}

export interface RejectNegotiationRequest {
  reason?: string | null;
}

// --- analytics ---

export interface StaleProductSummary {
  productId: string;
  productName: string;
  price: number;
  firstPublishedAtUtc: string;
}

export interface NegotiatedProductSummary {
  productId: string;
  productName: string;
  negotiationCount: number;
  averageDiscountPercent: number | null;
}

export interface GrowthSummaryResponse {
  totalProducts: number;
  staleProductCount: number;
  totalCommentInquiries: number;
  totalDmInquiries: number;
  commentInquiriesLast7Days: number;
  dmInquiriesLast7Days: number;
  totalNegotiations: number;
  negotiationsAgreedCount: number;
  negotiationsEscalatedCount: number;
  negotiationsLast7Days: number;
  /** Negotiations opened since UTC midnight today. */
  negotiationsToday: number;
  averageDiscountPercent: number | null;
  staleProducts: StaleProductSummary[];
  topNegotiatedProducts: NegotiatedProductSummary[];
  generatedAtUtc: string;
}

export interface ProductGrowthResponse {
  productId: string;
  productName: string;
  price: number;
  stockStatus: StockStatus;
  commentInquiryCount: number;
  dmInquiryCount: number;
  totalInquiryCount: number;
  negotiationCount: number;
  saleCount: number;
  inquiryToSaleRatio: number | null;
  averageDiscountPercent: number | null;
  isStale: boolean;
  lastInquiryAtUtc: string | null;
  lastSaleAtUtc: string | null;
  lastCalculatedAtUtc: string | null;
}

// --- admin ---

export interface AdminBusinessSummaryResponse {
  id: string;
  businessName: string;
  email: string;
  signupAtUtc: string;
  facebookConnected: boolean;
  facebookPageName: string | null;
  productCount: number;
  conversationCount: number;
  commentsHandledCount: number;
  lastActivityAtUtc: string;
  planTier: 'Free' | 'Pro';
  planUpdatedAtUtc: string | null;
}

export interface AdminBusinessDetailResponse extends AdminBusinessSummaryResponse {
  totalCommentsCount: number;
  negotiationCount: number;
  restockNotificationsSentCount: number;
}

/** Stage 0 of billing — no payment gateway yet, the admin grants this by hand. */
export interface SetPlanTierRequest {
  planTier: 'Free' | 'Pro';
}

export interface AdminPlatformStatsResponse {
  registeredBusinessCount: number;
  facebookConnectedCount: number;
  totalConversationCount: number;
  totalCommentsHandledCount: number;
  signupsLast30DaysCount: number;
}
