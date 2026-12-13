# Set up push notifications

Notifications need one VAPID key pair (ADR [0027](../explanation/adr/0027-push-notifications.md)). Without it Chalker starts and offers none.

## Generate the pair

With OpenSSL. The private key is printed: do not paste it anywhere but into the Secret.

```sh
pem=$(mktemp)
openssl ecparam -name prime256v1 -genkey -noout -out "$pem"
b64url() { base64 -w0 | tr '+/' '-_' | tr -d '='; }
echo "public:  $(openssl ec -in "$pem" -pubout -outform DER 2>/dev/null | tail -c 65 | b64url)"
echo "private: $(openssl ec -in "$pem" -outform DER 2>/dev/null | head -c 39 | tail -c 32 | b64url)"
rm "$pem"
```

## Give it to the pod

In `homelab-kubernetes-apps`, seal `Chalker__Push__PublicKey` and `Chalker__Push__PrivateKey` into the `secrets` SealedSecret of the `chalker` namespace (`apps/chalker/secrets.sealed.yaml`), on a branch and a pull request. Restart the pod once Argo CD has applied it:

```sh
kubectl -n chalker rollout restart deployment/chalker
```

The image must be able to reach the push services over HTTPS: see [configuration](../reference/configuration.md).

## Changing the pair

A new pair invalidates every subscription. Each athlete has to turn notifications on again on each of their devices. Keep the pair unless the private key has leaked.
