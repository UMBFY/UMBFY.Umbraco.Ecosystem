"""Offline acceptance-verifier tests; no network, real identities, credentials or Stripe calls."""
import copy
import io
import unittest
from unittest.mock import patch
from urllib.error import HTTPError
from email.message import Message

import verify as v


ORG = "10000000-0000-0000-0000-000000000001"
FOREIGN = "10000000-0000-0000-0000-000000000002"
PURCHASE = "10000000-0000-0000-0000-000000000003"
INSTALL = "10000000-0000-0000-0000-000000000004"
CHECKOUT = "10000000-0000-0000-0000-000000000005"
INVOICE = "10000000-0000-0000-0000-000000000006"
ENTITLEMENT = "10000000-0000-0000-0000-000000000007"
LICENSE = "10000000-0000-0000-0000-000000000008"
PAYMENT = "10000000-0000-0000-0000-000000000009"
RESERVATION = "10000000-0000-0000-0000-000000000010"
TOKENS = ("portal_fixture", "foreign_fixture", "finance_fixture", "support_fixture", "rk_test_fixture")


def arguments(phase):
    options = ["--phase", phase, "--organization", ORG, "--foreign-organization", FOREIGN,
               "--purchase", PURCHASE, "--installation", INSTALL, "--session", "cs_test_fixture",
               "--amount-minor", "1200", "--currency", "GBP"]
    if phase == "refunded":
        options += ["--refund", "re_fixture"]
    return options


class Fixture:
    def __init__(self, phase):
        self.args = v.parse(arguments(phase))
        pending = phase == "pending"
        refunded = phase == "refunded"
        access = "Revoked" if refunded else "Active"
        self.detail = {
            "purchase": {"id": PURCHASE, "organizationId": ORG, "organizationName": "Fixture",
                         "productName": "Fixture", "planName": "Fixture",
                         "status": "Pending" if pending else "Refunded" if refunded else "Completed",
                         "createdUtc": "2027-01-01T00:00:00Z",
                         "purchasedUtc": None if pending else "2027-01-01T00:00:00Z"},
            "checkoutStatus": "Pending" if pending else "Completed",
            "checkoutExpiresUtc": "2027-01-01T01:00:00Z",
            "paymentVerification": "NotRecorded" if pending else "VerifiedLedger",
            "invoiceId": None if pending else INVOICE,
            "currency": None if pending else "GBP",
            "paidMinor": None if pending else 1200,
            "refundedMinor": None if pending else 1200 if refunded else 0,
            "entitlementId": None if pending else ENTITLEMENT,
            "entitlementStatus": None if pending else access,
            "licenses": [] if pending else [{"id": LICENSE, "installationId": INSTALL,
                                               "installationName": "Fixture", "status": access}],
            "hasMoreLicenses": False,
            "refunds": [{"status": "Succeeded", "amountMinor": 1200, "currency": "GBP",
                         "requestedUtc": "2027-01-01T00:15:00Z",
                         "completedUtc": "2027-01-01T00:15:01Z"}] if refunded else [],
            "hasMoreRefunds": False,
        }
        self.admin = {"detail": copy.deepcopy(self.detail),
                      "refundPaymentId": PAYMENT if phase == "paid" else None,
                      "fullRefundAmountMinor": 1200 if phase == "paid" else None,
                      "canRequestFullRefund": phase == "paid"}
        self.provider = {"provider": "Stripe", "mode": "Test", "status": "Connected",
                         "secretKeyConfigured": True, "webhookSecretConfigured": True}
        self.session = {
            "id": "cs_test_fixture", "object": "checkout.session",
            "livemode": False, "mode": "payment", "currency": "gbp",
            "client_reference_id": CHECKOUT, "amount_total": 1200, "amount_subtotal": 1200,
            "status": "open" if pending else "complete", "payment_status": "unpaid" if pending else "paid",
            "metadata": {"umbfyPurchaseId": PURCHASE, "organizationId": ORG, "checkoutSessionId": CHECKOUT,
                         "productId": INVOICE, "planId": ENTITLEMENT, "priceId": PAYMENT},
            "line_items": {"has_more": False, "data": [
                {"quantity": 1, "amount_total": 1200, "amount_subtotal": 1200,
                 "price": {"type": "one_time", "unit_amount": 1200, "currency": "gbp", "livemode": False}}
            ]},
            "payment_intent": None if pending else {
                "id": "pi_fixture", "livemode": False, "status": "succeeded", "amount_received": 1200,
                "currency": "gbp", "latest_charge": {
                    "id": "ch_fixture", "livemode": False, "paid": True, "captured": True,
                    "disputed": False, "refunded": refunded, "amount": 1200, "currency": "gbp",
                    "amount_refunded": 1200 if refunded else 0,
                },
            },
        }
        self.refund = {"id": "re_fixture", "object": "refund", "payment_intent": "pi_fixture",
                       "charge": "ch_fixture", "status": "succeeded", "amount": 1200, "currency": "gbp",
                       "metadata": {"umbfyPurchaseId": PURCHASE, "umbfyRefundId": RESERVATION}}
        self.entitlements = [] if pending else [{
            "id": ENTITLEMENT, "organizationId": ORG, "productId": INVOICE, "planId": ENTITLEMENT,
            "sourceType": "Purchase", "validToUtc": None, "orgSubscriptionId": None, "status": access,
        }]
        self.subscriptions = []
        self.calls = []

    def fetch(self, url, token, label, expected=200):
        self.calls.append((url, token, label, expected))
        if expected != 200:
            return None
        return {
            "Provider configuration": self.provider,
            "Customer detail": self.detail,
            "Finance detail": self.admin,
            "Customer list": {"items": [self.detail["purchase"]], "hasMore": False},
            "Finance list": {"items": [self.detail["purchase"]], "hasMore": False},
            "Customer entitlements": self.entitlements, "Customer subscriptions": self.subscriptions,
            "Stripe checkout": self.session, "Stripe refund": self.refund,
        }[label]

    def run(self):
        v.verify(self.args, TOKENS, self.fetch)


class VerifierTests(unittest.TestCase):
    def test_all_phases_and_role_probes(self):
        for phase in ("pending", "paid", "refunded"):
            with self.subTest(phase=phase):
                fixture = Fixture(phase)
                fixture.run()
                probes = {label: (token, status) for _, token, label, status in fixture.calls if status != 200}
                self.assertEqual((None, 401), probes["Anonymous customer detail"])
                self.assertEqual((None, 401), probes["Anonymous finance detail"])
                self.assertEqual((TOKENS[1], 403), probes["Foreign organization list"])
                self.assertEqual((TOKENS[1], 404), probes["Foreign organization detail"])
                self.assertEqual((TOKENS[1], 404), probes["Foreign organization purchase ID"])
                self.assertEqual((TOKENS[0], 401), probes["Portal token on finance detail"])
                self.assertEqual((TOKENS[3], 403), probes["Support role on finance detail"])
                self.assertEqual((TOKENS[2], 401), probes["Finance token on customer detail"])
                for url, token, _, _ in fixture.calls:
                    if url.startswith(v.STRIPE + "/"):
                        self.assertEqual(TOKENS[-1], token)
                    else:
                        self.assertTrue(url.startswith("http://127.0.0.1:5088/"))
                        self.assertNotEqual(TOKENS[-1], token)

    def test_rejects_live_mode_before_stripe_read(self):
        fixture = Fixture("paid")
        fixture.provider["mode"] = "Live"
        with self.assertRaisesRegex(v.VerificationError, "Test mode"):
            fixture.run()
        self.assertFalse(any(url.startswith(v.STRIPE) for url, *_ in fixture.calls))

    def test_rejects_wrong_provider_session_or_amount(self):
        for changes in ({"livemode": True}, {"id": "cs_test_wrong"}, {"amount_total": 1},
                        {"metadata": {**Fixture("paid").session["metadata"], "organizationId": FOREIGN}}):
            fixture = Fixture("paid")
            fixture.session.update(changes)
            with self.assertRaises(v.VerificationError):
                fixture.run()

    def test_rejects_early_entitlement_and_customer_finance_field(self):
        for changes in ({"entitlementId": ENTITLEMENT}, {"refundPaymentId": PAYMENT}):
            fixture = Fixture("pending")
            fixture.detail.update(changes)
            with self.assertRaises(v.VerificationError):
                fixture.run()

    def test_rejects_pending_or_revoked_wrong_licence(self):
        fixture = Fixture("refunded")
        fixture.detail["licenses"][0]["status"] = "Active"
        with self.assertRaises(v.VerificationError):
            fixture.run()
        fixture = Fixture("paid")
        fixture.admin["canRequestFullRefund"] = False
        with self.assertRaises(v.VerificationError):
            fixture.run()

    def test_rejects_mismatched_or_duplicate_refund(self):
        fixture = Fixture("refunded")
        fixture.refund["metadata"]["umbfyPurchaseId"] = FOREIGN
        with self.assertRaises(v.VerificationError):
            fixture.run()
        fixture = Fixture("refunded")
        fixture.detail["refunds"].append(copy.deepcopy(fixture.detail["refunds"][0]))
        with self.assertRaises(v.VerificationError):
            fixture.run()

    def test_rejects_expiring_or_duplicate_perpetual_entitlement_and_subscription(self):
        fixture = Fixture("paid")
        fixture.entitlements[0]["validToUtc"] = "2027-01-02T00:00:00Z"
        with self.assertRaises(v.VerificationError):
            fixture.run()
        fixture = Fixture("refunded")
        fixture.entitlements.append(copy.deepcopy(fixture.entitlements[0]))
        with self.assertRaises(v.VerificationError):
            fixture.run()
        fixture = Fixture("paid")
        fixture.subscriptions.append({"id": PAYMENT})
        with self.assertRaises(v.VerificationError):
            fixture.run()

    def test_rejects_truncated_evidence(self):
        fixture = Fixture("refunded")
        fixture.detail["hasMoreRefunds"] = True
        with self.assertRaises(v.VerificationError):
            fixture.run()

    def test_loopback_only_and_no_live_session(self):
        for origin in ("https://example.invalid:443", "http://localhost:5088",
                       "http://127.0.0.1:5088@other.invalid", "http://127.0.0.1:5088/x",
                       "http://127.0.0.1:5088?x=y", "http://127.0.0.1"):
            with self.subTest(origin=origin), self.assertRaises(v.VerificationError):
                v.api_origin(origin)
        self.assertEqual("https://[::1]:5088", v.api_origin("https://[::1]:5088/"))
        options = arguments("paid")
        options[options.index("cs_test_fixture")] = "cs_live_fixture"
        with self.assertRaises(v.VerificationError):
            v.parse(options)

    def test_credentials_are_separate_and_test_only(self):
        env = dict(zip(("UMBFY_SANDBOX_PORTAL_TOKEN", "UMBFY_SANDBOX_FOREIGN_TOKEN",
                        "UMBFY_SANDBOX_FINANCE_TOKEN", "UMBFY_SANDBOX_SUPPORT_TOKEN",
                        "UMBFY_SANDBOX_STRIPE_READ_KEY"), TOKENS))
        self.assertEqual(TOKENS, v.read_tokens(env))
        env["UMBFY_SANDBOX_STRIPE_READ_KEY"] = "sk_live_fixture"
        with self.assertRaises(v.VerificationError):
            v.read_tokens(env)
        env["UMBFY_SANDBOX_STRIPE_READ_KEY"] = "rk_test_fixture"
        env["UMBFY_SANDBOX_FOREIGN_TOKEN"] = env["UMBFY_SANDBOX_PORTAL_TOKEN"]
        with self.assertRaises(v.VerificationError):
            v.read_tokens(env)

    def test_http_get_rejects_redirect_and_redacts_provider_body(self):
        client = v.ReadClient()
        self.assertIsNone(v.NoRedirect().redirect_request(None, None, 302, "", {}, "https://other.invalid"))
        error = HTTPError("https://example.invalid/private", 302, "private", {}, io.BytesIO(b"private body"))
        with patch.object(client.opener, "open", side_effect=error) as opened:
            with self.assertRaisesRegex(v.VerificationError, "^Test: unexpected HTTP status\\.$"):
                client.get("https://example.invalid/private", "fixture", "Test")
            request = opened.call_args.args[0]
            self.assertEqual("GET", request.get_method())
            self.assertEqual("Bearer fixture", request.get_header("Authorization"))

    def test_expected_denial_does_not_parse_response(self):
        client = v.ReadClient()
        error = HTTPError("https://example.invalid", 404, "private", {}, io.BytesIO(b"private body"))
        with patch.object(client.opener, "open", side_effect=error):
            self.assertIsNone(client.get("https://example.invalid", "fixture", "Denied", 404))

    def test_unexpected_success_cannot_satisfy_denial(self):
        client = v.ReadClient()
        response = io.BytesIO(b"{}")
        response.status = 200
        with patch.object(client.opener, "open", return_value=response):
            with self.assertRaisesRegex(v.VerificationError, "unexpected success"):
                client.get("https://example.invalid", "fixture", "Denied", 404)

    def test_bounded_response_and_content_type(self):
        client = v.ReadClient()
        for content_type, body in (("text/html", b"private"),
                                   ("application/json", b"x" * (v.MAX_RESPONSE + 1))):
            response = io.BytesIO(body)
            response.status = 200
            response.headers = Message()
            response.headers["Content-Type"] = content_type
            with patch.object(client.opener, "open", return_value=response):
                with self.assertRaises(v.VerificationError):
                    client.get("https://example.invalid", "fixture", "Response")

    def test_main_reports_redacted_malformed_evidence(self):
        stderr = io.StringIO()
        with patch.object(v, "read_tokens", return_value=TOKENS), patch.object(
            v, "verify", side_effect=KeyError("private")
        ), patch("sys.stderr", stderr):
            self.assertEqual(1, v.main(arguments("paid")))
        self.assertEqual("FAIL: malformed or incomplete evidence.\n", stderr.getvalue())


if __name__ == "__main__":
    unittest.main()
