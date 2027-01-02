#!/usr/bin/env python3
"""Read-only acceptance checks for an operator-created disposable Stripe Sandbox purchase."""
import argparse
import http.client
import json
import os
import re
import sys
import uuid
from urllib.error import HTTPError
from urllib.parse import urlencode, urlsplit
from urllib.request import HTTPRedirectHandler, ProxyHandler, Request, build_opener

MAX_RESPONSE = 2 * 1024 * 1024
STRIPE = "https://api.stripe.com/v1"
ROOT_FIELDS = {
    "purchase", "checkoutStatus", "checkoutExpiresUtc", "paymentVerification",
    "invoiceId", "currency", "paidMinor", "refundedMinor", "entitlementId",
    "entitlementStatus", "licenses", "hasMoreLicenses", "refunds", "hasMoreRefunds",
}
PURCHASE_FIELDS = {
    "id", "organizationId", "organizationName", "productName", "planName",
    "status", "createdUtc", "purchasedUtc",
}
LICENSE_FIELDS = {"id", "installationId", "installationName", "status"}
REFUND_FIELDS = {"status", "amountMinor", "currency", "requestedUtc", "completedUtc"}


class VerificationError(Exception):
    """Only constant, non-sensitive failure descriptions may be used."""


def require(condition, message):
    if not condition:
        raise VerificationError(message)


def identifier(value, prefix):
    return isinstance(value, str) and re.fullmatch(
        re.escape(prefix) + r"[A-Za-z0-9_]{1,220}", value
    ) is not None


def guid(value):
    try:
        parsed = uuid.UUID(str(value))
        return str(parsed) if parsed.int != 0 else None
    except (ValueError, AttributeError, TypeError):
        return None


def api_origin(value):
    try:
        uri = urlsplit(value)
        valid = (
            uri.scheme in ("http", "https")
            and uri.hostname in ("127.0.0.1", "::1")
            and uri.username is None and uri.password is None
            and uri.path in ("", "/") and not uri.query and not uri.fragment
            and uri.port is not None and 0 < uri.port <= 65535
        )
        # Reconstruct solely from the validated numeric loopback address and port.
        require(valid, "API must be a numeric loopback origin with an explicit port.")
        host = "[::1]" if uri.hostname == "::1" else "127.0.0.1"
        return f"{uri.scheme}://{host}:{uri.port}"
    except ValueError:
        raise VerificationError("API must be a numeric loopback origin with an explicit port.") from None


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


class ReadClient:
    def __init__(self):
        # No proxy (including environment proxies), redirect, cookie jar or automatic retries.
        self.opener = build_opener(ProxyHandler({}), NoRedirect())

    def get(self, url, token, label, expected=200):
        headers = {"Accept": "application/json"}
        if token:
            headers["Authorization"] = "Bearer " + token
        request = Request(url, headers=headers, method="GET")
        try:
            with self.opener.open(request, timeout=20) as response:
                require(response.status == expected == 200, label + ": unexpected success status.")
                require(response.headers.get_content_type() == "application/json",
                        label + ": response was not JSON.")
                data = response.read(MAX_RESPONSE + 1)
                require(len(data) <= MAX_RESPONSE, label + ": response exceeded the size limit.")
                return json.loads(data)
        except HTTPError as error:
            error.close()
            if expected != 200 and error.code == expected:
                return None
            raise VerificationError(label + ": unexpected HTTP status.") from None
        except (OSError, ValueError, http.client.HTTPException):
            raise VerificationError(label + ": request or response failed.") from None


def require_object(value, allowed, label):
    require(isinstance(value, dict) and set(value) <= allowed, label + ": unexpected response fields.")


def verify_detail(detail, args):
    require_object(detail, ROOT_FIELDS, "Customer purchase")
    purchase = detail["purchase"]
    require_object(purchase, PURCHASE_FIELDS, "Customer purchase identity")
    require(guid(purchase["id"]) == args.purchase and guid(purchase["organizationId"]) == args.organization,
            "Customer purchase identity did not match.")
    licenses, refunds = detail["licenses"], detail["refunds"]
    require(isinstance(licenses, list) and isinstance(refunds, list)
            and detail["hasMoreLicenses"] is False and detail["hasMoreRefunds"] is False,
            "Purchase details were incomplete or truncated.")
    for item in licenses:
        require_object(item, LICENSE_FIELDS, "Customer licence")
    for item in refunds:
        require_object(item, REFUND_FIELDS, "Customer refund")

    if args.phase == "pending":
        require(purchase["status"] == "Pending" and detail["checkoutStatus"] == "Pending"
                and detail["paymentVerification"] == "NotRecorded"
                and all(detail.get(key) is None for key in (
                    "invoiceId", "currency", "paidMinor", "refundedMinor", "entitlementId", "entitlementStatus"))
                and purchase.get("purchasedUtc") is None and not licenses and not refunds,
                "Pending checkout already exposes payment or licence evidence.")
        return

    refunded = args.phase == "refunded"
    status = "Refunded" if refunded else "Completed"
    access = "Revoked" if refunded else "Active"
    require(purchase["status"] == status and detail["checkoutStatus"] == "Completed"
            and detail["paymentVerification"] == "VerifiedLedger"
            and guid(detail.get("invoiceId")) is not None and guid(detail.get("entitlementId")) is not None
            and purchase.get("purchasedUtc") is not None
            and detail["currency"].upper() == args.currency
            and detail["paidMinor"] == args.amount_minor
            and detail["refundedMinor"] == (args.amount_minor if refunded else 0)
            and detail["entitlementStatus"] == access,
            "Purchase ledger, amount or entitlement did not match the expected phase.")
    require(len(licenses) == 1 and guid(licenses[0].get("id")) is not None
            and guid(licenses[0].get("installationId")) == args.installation
            and licenses[0]["status"] == access,
            "Exactly one expected installation licence must have the expected status.")
    if refunded:
        require(len(refunds) == 1 and refunds[0]["status"] == "Succeeded"
                and refunds[0]["amountMinor"] == args.amount_minor
                and refunds[0]["currency"].upper() == args.currency and refunds[0].get("completedUtc") is not None,
                "Exactly one completed full refund was expected.")
    else:
        require(not refunds, "An unexpected refund exists before the refund step.")


def verify_stripe(session, args, fetch, stripe_key):
    metadata = session["metadata"]
    require(session["id"] == args.session and session["object"] == "checkout.session"
            and session["livemode"] is False and session["mode"] == "payment"
            and guid(metadata["umbfyPurchaseId"]) == args.purchase
            and guid(metadata["organizationId"]) == args.organization
            and guid(metadata["checkoutSessionId"]) is not None
            and guid(metadata["checkoutSessionId"]) == guid(session["client_reference_id"])
            and all(guid(metadata[key]) is not None for key in ("productId", "planId", "priceId"))
            and session["currency"].upper() == args.currency
            and session["amount_subtotal"] == session["amount_total"] == args.amount_minor,
            "Stripe Sandbox session identity, mode or amount did not match.")
    lines = session["line_items"]
    require(lines["has_more"] is False and len(lines["data"]) == 1, "Expected exactly one Stripe line item.")
    line = lines["data"][0]
    price = line["price"]
    require(line["quantity"] == 1 and line["amount_total"] == line["amount_subtotal"] == args.amount_minor
            and price["type"] == "one_time" and price["unit_amount"] == args.amount_minor
            and price["currency"].upper() == args.currency and price["livemode"] is False,
            "Stripe line item was not the expected one-time price.")
    if args.phase == "pending":
        require(session["status"] == "open" and session["payment_status"] == "unpaid",
                "Stripe checkout is not open and unpaid.")
        return

    intent = session["payment_intent"]
    charge = intent["latest_charge"]
    refunded = args.phase == "refunded"
    require(session["status"] == "complete" and session["payment_status"] == "paid"
            and identifier(intent["id"], "pi_") and intent["livemode"] is False
            and intent["status"] == "succeeded" and intent["amount_received"] == args.amount_minor
            and intent["currency"].upper() == args.currency
            and identifier(charge["id"], "ch_") and charge["livemode"] is False
            and charge["paid"] is True and charge["captured"] is True and charge["disputed"] is False
            and charge["refunded"] is refunded and charge["amount"] == args.amount_minor
            and charge["currency"].upper() == args.currency
            and charge["amount_refunded"] == (args.amount_minor if refunded else 0),
            "Stripe payment or charge did not match the expected phase.")
    if refunded:
        refund = fetch(f"{STRIPE}/refunds/{args.refund}", stripe_key, "Stripe refund")
        require(refund["id"] == args.refund and refund["object"] == "refund"
                and refund["payment_intent"] == intent["id"] and refund["charge"] == charge["id"]
                and refund["status"] == "succeeded" and refund["amount"] == args.amount_minor
                and refund["currency"].upper() == args.currency
                and guid(refund["metadata"]["umbfyPurchaseId"]) == args.purchase
                and guid(refund["metadata"]["umbfyRefundId"]) is not None,
                "Stripe full refund did not match the reserved purchase.")


def verify(args, tokens, fetch):
    portal, foreign, finance, support, stripe = tokens
    base = args.api
    origin = f"{base}/api/portal/v1/organizations"
    owner_list = f"{origin}/{args.organization}/purchases"
    owner_detail = f"{owner_list}/{args.purchase}"
    foreign_detail = f"{origin}/{args.foreign_organization}/purchases/{args.purchase}"
    admin = f"{base}/api/admin/v1/finance/purchases"
    admin_detail = f"{admin}/{args.purchase}"
    provider = fetch(f"{base}/api/admin/v1/payment-providers/Stripe/status", finance, "Provider configuration")
    require(provider["provider"] == "Stripe" and provider["mode"] == "Test"
            and provider["status"] == "Connected" and provider["secretKeyConfigured"] is True
            and provider["webhookSecretConfigured"] is True, "API does not report configured Stripe Test mode.")

    fetch(owner_detail, None, "Anonymous customer detail", 401)
    fetch(admin_detail, None, "Anonymous finance detail", 401)
    fetch(owner_list, foreign, "Foreign organization list", 403)
    fetch(owner_detail, foreign, "Foreign organization detail", 404)
    fetch(foreign_detail, foreign, "Foreign organization purchase ID", 404)
    fetch(admin_detail, portal, "Portal token on finance detail", 401)
    fetch(admin_detail, support, "Support role on finance detail", 403)
    fetch(owner_detail, finance, "Finance token on customer detail", 401)

    detail = fetch(owner_detail, portal, "Customer detail")
    verify_detail(detail, args)
    admin_value = fetch(admin_detail, finance, "Finance detail")
    require_object(admin_value, {"detail", "refundPaymentId", "fullRefundAmountMinor", "canRequestFullRefund"},
                   "Finance detail")
    require(admin_value["detail"] == detail, "Customer and finance details differ; rerun after convergence.")
    if args.phase == "paid":
        require(admin_value["canRequestFullRefund"] is True
                and guid(admin_value.get("refundPaymentId")) is not None
                and admin_value["fullRefundAmountMinor"] == args.amount_minor,
                "Finance cannot request the exact full refund.")
    else:
        require(admin_value["canRequestFullRefund"] is False
                and admin_value.get("refundPaymentId") is None
                and admin_value.get("fullRefundAmountMinor") is None,
                "Finance exposes a refund target outside the paid phase.")

    for url, token, label in ((owner_list, portal, "Customer list"), (admin, finance, "Finance list")):
        listing = fetch(url + "?take=100", token, label)
        require(listing["hasMore"] is False, label + ": use a disposable dataset of at most 100 purchases.")
        matches = [item for item in listing["items"] if guid(item.get("id")) == args.purchase]
        require(len(matches) == 1 and matches[0] == detail["purchase"], label + ": purchase row mismatch.")
        if label == "Customer list":
            for item in listing["items"]:
                require_object(item, PURCHASE_FIELDS, label)
                require(guid(item["organizationId"]) == args.organization, label + ": foreign organization row.")

    subscriptions = fetch(f"{origin}/{args.organization}/subscriptions", portal, "Customer subscriptions")
    require(subscriptions == [], "The isolated one-time customer unexpectedly has a subscription.")
    entitlements = fetch(f"{origin}/{args.organization}/entitlements", portal, "Customer entitlements")
    require(isinstance(entitlements, list), "Entitlement response was not a list.")
    purchases = [item for item in entitlements if item["sourceType"] == "Purchase"]
    grant = None
    if args.phase == "pending":
        require(not purchases, "The isolated customer already has a purchase entitlement.")
    else:
        require(len(purchases) == 1, "Expected exactly one purchase-source entitlement after completion.")
        grant = purchases[0]
        require(guid(grant["id"]) == guid(detail["entitlementId"])
                and guid(grant["organizationId"]) == args.organization
                and grant.get("orgSubscriptionId") is None and grant.get("validToUtc") is None
                and grant["status"] == detail["entitlementStatus"],
                "Purchase grant has a usage expiry, subscription or mismatched identity/status.")

    query = urlencode([("expand[]", "line_items"), ("expand[]", "payment_intent.latest_charge")])
    session = fetch(f"{STRIPE}/checkout/sessions/{args.session}?{query}", stripe, "Stripe checkout")
    verify_stripe(session, args, fetch, stripe)
    if grant is not None:
        require(guid(grant["productId"]) == guid(session["metadata"]["productId"])
                and guid(grant["planId"]) == guid(session["metadata"]["planId"]),
                "Stripe product/plan does not match the issued perpetual grant.")


def parse(argv):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--api", default="http://127.0.0.1:5088")
    parser.add_argument("--phase", choices=("pending", "paid", "refunded"), required=True)
    parser.add_argument("--organization", required=True)
    parser.add_argument("--foreign-organization", required=True)
    parser.add_argument("--purchase", required=True)
    parser.add_argument("--session", required=True, help="Stripe cs_test_ ID, not the checkout URL")
    parser.add_argument("--installation")
    parser.add_argument("--amount-minor", required=True, type=int)
    parser.add_argument("--currency", required=True)
    parser.add_argument("--refund", help="Stripe re_ ID; required only for refunded phase")
    args = parser.parse_args(argv)
    args.api = api_origin(args.api)
    for name in ("organization", "foreign_organization", "purchase", "installation"):
        value = getattr(args, name)
        if value is not None:
            setattr(args, name, guid(value))
            require(getattr(args, name) is not None, "A supplied identity is not a non-empty GUID.")
    require(args.organization != args.foreign_organization, "Customer organizations must be distinct.")
    require(identifier(args.session, "cs_test_"), "Only a Stripe cs_test_ session ID is allowed.")
    require(args.phase == "pending" or args.installation is not None, "Paid and refunded phases require an installation.")
    require((args.phase == "refunded" and identifier(args.refund, "re_"))
            or (args.phase != "refunded" and args.refund is None), "Refund ID is required only for refunded phase.")
    args.currency = args.currency.upper()
    require(0 < args.amount_minor <= 99999999 and re.fullmatch(r"[A-Z]{3}", args.currency),
            "Use a positive minor-unit amount and a three-letter currency.")
    return args


def read_tokens(env):
    names = ("UMBFY_SANDBOX_PORTAL_TOKEN", "UMBFY_SANDBOX_FOREIGN_TOKEN",
             "UMBFY_SANDBOX_FINANCE_TOKEN", "UMBFY_SANDBOX_SUPPORT_TOKEN", "UMBFY_SANDBOX_STRIPE_READ_KEY")
    tokens = tuple(env.get(name, "") for name in names)
    require(all(re.fullmatch(r"[A-Za-z0-9_.-]{1,8192}", value) for value in tokens)
            and len(set(tokens)) == len(tokens), "Supply distinct credentials via the documented environment variables.")
    require(identifier(tokens[-1], "sk_test_") or identifier(tokens[-1], "rk_test_"),
            "Only a Stripe test or restricted test key is allowed.")
    return tokens


def main(argv=None):
    try:
        args = parse(argv)
        tokens = read_tokens(os.environ)
        verify(args, tokens, ReadClient().get)
    except VerificationError as error:
        print(f"FAIL: {error}", file=sys.stderr)
        return 1
    except (KeyError, TypeError, ValueError, AttributeError, IndexError, OverflowError):
        print("FAIL: malformed or incomplete evidence.", file=sys.stderr)
        return 1
    # No raw responses, credentials, identifiers, amounts or customer data in the report.
    print(f"PASS: {args.phase} Stripe Sandbox payment and API access checks (read-only).")
    return 0


if __name__ == "__main__":
    sys.exit(main())
