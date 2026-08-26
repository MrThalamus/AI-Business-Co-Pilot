/**
 * Every price on the landing page goes through here, so the ৳ sign, the grouping
 * and the absence of decimals are decided in one place rather than in nine demos.
 *
 * `en-US` grouping is deliberate: Bangladeshi sellers write retail prices as
 * 1,800 rather than in the lakh/crore grouping, and the figures on this page are
 * all three and four digits.
 */
export const taka = (amount: number) => `৳${amount.toLocaleString('en-US')}`;
